using System.Formats.Asn1;
using System.Net;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;

namespace BossOfTheDungeons.Relay;

public sealed class RelayIdentity : IDisposable
{
    private const UnixFileMode Secret = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode DirectoryMode = Secret | UnixFileMode.UserExecute;
    private const string ServerAuth = "1.3.6.1.5.5.7.3.1";
    private const string Permissions = "Оставьте доступ к каталогу и файлам ретранслятора только владельцу.";
    private const string InvalidKey = "В host.key должно быть 64 знака. Допустимы цифры от 0 до 9 и заглавные буквы от A до F.";
    private const string InvalidCertificate = "Проверьте имя хоста и срок действия сертификата. Убедитесь, что host.key и relay.pfx взяты из одного каталога.";

    internal X509Certificate2 Certificate { get; }
    internal string Fingerprint { get; }
    internal string Token { get; }

    private RelayIdentity(X509Certificate2 certificate, string token)
    {
        Certificate = certificate;
        Fingerprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        Token = token;
    }

    public void Dispose() => Certificate.Dispose();

    internal static RelayIdentity Open(string directory, Uri advertised)
    {
        var folder = new DirectoryInfo(directory);
        if (OperatingSystem.IsWindows()) folder.Create(PrivateAcl(new DirectorySecurity()));
        else Directory.CreateDirectory(folder.FullName, DirectoryMode);
        CheckAccess(folder);

        string host = advertised.IdnHost;
        var key = new FileInfo(Path.Combine(folder.FullName, "host.key"));
        var pfx = new FileInfo(Path.Combine(folder.FullName, "relay.pfx"));
        // A missing file may belong to a live installation. Only an empty directory
        // authorizes issuing a new pair. CreateNew prevents concurrent replacement.
        if (!folder.EnumerateFileSystemInfos().Any())
        {
            string secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            byte[] data = Issue(host, secret);
            Create(key, Encoding.ASCII.GetBytes(secret + "\n"));
            Create(pfx, data);
        }
        else if (!key.Exists || !pfx.Exists)
            throw new InvalidDataException("Не хватает host.key или relay.pfx. Восстановите пару из резервной копии. Для первого запуска выберите пустой каталог.");

        CheckAccess(key);
        CheckAccess(pfx);
        string token = ReadToken(key.FullName);
        if (pfx.Length is < 1 or > 16 * 1024) throw new InvalidDataException(InvalidCertificate);
        byte[] encoded = File.ReadAllBytes(pfx.FullName);
        // The PKCS#12 loader accepts trailing junk after an intact first value.
        if (!AsnDecoder.TryReadEncodedValue(encoded, AsnEncodingRules.BER, out _, out _, out _, out int used)
            || used != encoded.Length)
            throw new InvalidDataException(InvalidCertificate);
        try
        {
            // Schannel needs a user key container for the listener. It is
            // removed on disposal. OpenSSL can keep the key fully in memory.
            var flags = OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet;
            var certificate = X509CertificateLoader.LoadPkcs12(encoded, token, flags,
                new Pkcs12LoaderLimits { MaxKeys = 1, MaxCertificates = 1 });
            try
            {
                if (!CanServe(certificate, host)) throw new InvalidDataException(InvalidCertificate);
                return new(certificate, token);
            }
            catch
            {
                certificate.Dispose();
                throw;
            }
        }
        catch (CryptographicException)
        {
            throw new InvalidDataException(InvalidCertificate);
        }
    }

    private static bool CanServe(X509Certificate2 certificate, string host)
    {
        var now = DateTime.UtcNow;
        var extensions = certificate.Extensions;
        return certificate.HasPrivateKey && certificate.NotBefore.ToUniversalTime() <= now &&
            certificate.NotAfter.ToUniversalTime() > now &&
            certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData) &&
            certificate.MatchesHostname(host, allowWildcards: false, allowCommonName: false) &&
            extensions.OfType<X509BasicConstraintsExtension>().Any(e => !e.CertificateAuthority) &&
            extensions.OfType<X509KeyUsageExtension>().Any(e => e.KeyUsages.HasFlag(X509KeyUsageFlags.DigitalSignature)) &&
            extensions.OfType<X509EnhancedKeyUsageExtension>()
                .Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == ServerAuth));
    }

    public static string ReadToken(string path)
    {
        var key = new FileInfo(path);
        if (!key.Exists) throw new InvalidDataException(InvalidKey);
        if (key.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
            !OperatingSystem.IsWindows() && key.UnixFileMode is not (Secret or UnixFileMode.UserRead))
            throw new UnauthorizedAccessException(Permissions);
        if (key.Length is < 64 or > 66) throw new InvalidDataException(InvalidKey);
        Span<byte> data = stackalloc byte[66];
        using var stream = key.OpenRead();
        stream.ReadExactly(data[..(int)key.Length]);
        if (stream.ReadByte() != -1 || data[64..(int)key.Length] is not ([] or [(byte)'\n'] or [(byte)'\r', (byte)'\n']))
            throw new InvalidDataException(InvalidKey);
        string token = Encoding.ASCII.GetString(data[..64]);
        if (!token.All(char.IsAsciiHexDigitUpper)) throw new InvalidDataException(InvalidKey);
        return token;
    }

    private static byte[] Issue(string host, string token)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=BossOfTheDungeons Relay", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        if (IPAddress.TryParse(host, out var address)) names.AddIpAddress(address);
        else names.AddDnsName(host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new(ServerAuth) }, false));
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddYears(1));
        return certificate.ExportPkcs12(Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, token);
    }

    private static void Create(FileInfo file, byte[] bytes)
    {
        using var stream = OperatingSystem.IsWindows()
            ? file.Create(FileMode.CreateNew, FileSystemRights.Write, FileShare.None, 4096, FileOptions.None, PrivateAcl(new FileSecurity()))
            : file.Open(new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                UnixCreateMode = Secret
            });
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    [SupportedOSPlatform("windows")]
    private static T PrivateAcl<T>(T acl) where T : FileSystemSecurity
    {
        using var owner = WindowsIdentity.GetCurrent();
        acl.SetOwner(owner.User!);
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        var flags = acl is DirectorySecurity ? InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit : InheritanceFlags.None;
        acl.AddAccessRule(new FileSystemAccessRule(owner.User!, FileSystemRights.FullControl,
            flags, PropagationFlags.None, AccessControlType.Allow));
        return acl;
    }

    private static void CheckAccess(FileSystemInfo entry)
    {
        entry.Refresh();
        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new UnauthorizedAccessException(Permissions);
        if (!OperatingSystem.IsWindows())
        {
            if (entry.UnixFileMode != (entry is DirectoryInfo ? DirectoryMode : Secret))
                throw new UnauthorizedAccessException(Permissions);
            return;
        }
        using var owner = WindowsIdentity.GetCurrent();
        FileSystemSecurity acl = entry is DirectoryInfo folder ? folder.GetAccessControl() : ((FileInfo)entry).GetAccessControl();
        bool granted = false;
        foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow) continue;
            if (!Equals(rule.IdentityReference, owner.User)) throw new UnauthorizedAccessException(Permissions);
            granted = true;
        }
        if (!granted || !Equals(acl.GetOwner(typeof(SecurityIdentifier)), owner.User))
            throw new UnauthorizedAccessException(Permissions);
    }
}

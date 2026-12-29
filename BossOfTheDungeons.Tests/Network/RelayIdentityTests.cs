using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using BossOfTheDungeons.Network;

namespace BossOfTheDungeons.Tests.Network;

public sealed class RelayIdentityTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("botd-identity-");
    private static readonly Uri Address = new("https://relay.example.test:8443/");
    private string Folder => Path.Combine(_root.FullName, "private");
    private string Key => Path.Combine(Folder, "host.key");
    private string Pfx => Path.Combine(Folder, "relay.pfx");
    private const string Sample = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    public void Dispose() => _root.Delete(true);

    [Theory]
    [InlineData("https://192.0.2.14:8443/")]
    [InlineData("https://[2001:db8::17]:443/")]
    [InlineData("https://relay.example.test/")]
    public void FirstStartCreatesAServerIdentityAndReopeningKeepsIt(string address)
    {
        var uri = new Uri(address);
        string pin, token;
        using (var first = RelayIdentity.Open(Folder, uri))
        {
            var cert = first.Certificate;
            Assert.True(cert.HasPrivateKey);
            Assert.Equal(cert.Issuer, cert.Subject);
            Assert.True(cert.MatchesHostname(uri.IdnHost, allowWildcards: false, allowCommonName: false));
            Assert.False(cert.MatchesHostname("other.example.test", allowWildcards: false, allowCommonName: false));
            Assert.False(Assert.Single(cert.Extensions.OfType<X509BasicConstraintsExtension>()).CertificateAuthority);
            var eku = Assert.Single(cert.Extensions.OfType<X509EnhancedKeyUsageExtension>());
            Assert.Equal("1.3.6.1.5.5.7.3.1", Assert.Single(eku.EnhancedKeyUsages.Cast<Oid>()).Value);
            var now = DateTime.UtcNow;
            Assert.InRange(cert.NotBefore.ToUniversalTime(), now.AddMinutes(-10), now);
            Assert.InRange(cert.NotAfter.ToUniversalTime(), now.AddDays(364), now.AddDays(367));
            pin = first.Fingerprint;
            token = first.Token;
            Assert.Equal(Convert.ToHexString(SHA256.HashData(cert.RawData)), pin);
            Assert.Matches("^[0-9A-F]{64}$", token);
            Assert.NotEqual(pin, token);
            Assert.Equal(token, RelayIdentity.ReadToken(Key));
            Assert.DoesNotContain(token, first.ToString()!);
            Assert.Equal(2, Directory.GetFiles(Folder).Length);
        }
        byte[] key = File.ReadAllBytes(Key);
        byte[] pfx = File.ReadAllBytes(Pfx);
        using var reopened = RelayIdentity.Open(Folder, uri);
        Assert.Equal(pin, reopened.Fingerprint);
        Assert.Equal(token, reopened.Token);
        Assert.Equal(key, File.ReadAllBytes(Key));
        Assert.Equal(pfx, File.ReadAllBytes(Pfx));
        using var signer = reopened.Certificate.GetECDsaPrivateKey()!;
        using var verifier = reopened.Certificate.GetECDsaPublicKey()!;
        byte[] signature = signer.SignData("probe"u8, HashAlgorithmName.SHA256);
        Assert.True(verifier.VerifyData("probe"u8, signature, HashAlgorithmName.SHA256));
    }

    [Fact]
    public async Task ServiceExitsOnExpiryAndWarnsBeforehand()
    {
        using var log = new StringWriter();
        Assert.Equal(2, await RelayServer.ServeUntilExpiry(DateTime.UtcNow.AddSeconds(-1), log,
            TestContext.Current.CancellationToken));
        Assert.Contains("истёк", log.ToString());
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var running = RelayServer.ServeUntilExpiry(DateTime.UtcNow.AddDays(10), log, stop.Token);
        Assert.Contains("Замените сертификат", log.ToString());
        Assert.False(running.IsCompleted);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
    }

    [Fact]
    public void ANameChangeRequiresADifferentDirectory()
    {
        using var original = RelayIdentity.Open(Folder, Address);
        var other = new Uri("https://other.example.test:8443/");
        var error = Assert.Throws<InvalidDataException>(() => RelayIdentity.Open(Folder, other));
        Assert.DoesNotContain(original.Token, error.ToString());
        using var again = RelayIdentity.Open(Folder, new Uri("https://RELAY.example.test:443/"));
        Assert.Equal(original.Fingerprint, again.Fingerprint);
        using var replacement = RelayIdentity.Open(Path.Combine(_root.FullName, "replacement"), other);
        Assert.NotEqual(original.Fingerprint, replacement.Fingerprint);
        Assert.NotEqual(original.Token, replacement.Token);
    }

    [Theory]
    [InlineData("missing-key")]
    [InlineData("missing-certificate")]
    [InlineData("malformed-key")]
    [InlineData("different-key")]
    [InlineData("damaged-certificate")]
    [InlineData("truncated-certificate")]
    [InlineData("appended-certificate")]
    public void AnIncompleteOrDamagedPairIsNeverReplaced(string problem)
    {
        using var original = RelayIdentity.Open(Folder, Address);
        switch (problem)
        {
            case "missing-key": File.Delete(Key); break;
            case "missing-certificate": File.Delete(Pfx); break;
            case "malformed-key": File.WriteAllText(Key, original.Token + "!"); break;
            case "different-key": File.WriteAllText(Key, Sample); break;
            case "damaged-certificate":
                var bytes = File.ReadAllBytes(Pfx);
                bytes[bytes.Length / 2] ^= 0x80;
                File.WriteAllBytes(Pfx, bytes);
                break;
            case "truncated-certificate": File.WriteAllBytes(Pfx, File.ReadAllBytes(Pfx)[..^1]); break;
            case "appended-certificate": File.AppendAllText(Pfx, "bad"); break;
        }
        byte[]? key = File.Exists(Key) ? File.ReadAllBytes(Key) : null;
        byte[]? pfx = File.Exists(Pfx) ? File.ReadAllBytes(Pfx) : null;
        var error = Assert.Throws<InvalidDataException>(() => RelayIdentity.Open(Folder, Address));
        Assert.DoesNotContain(original.Token, error.ToString());
        Assert.DoesNotContain(Sample, error.ToString());
        Assert.Equal(key, File.Exists(Key) ? File.ReadAllBytes(Key) : null);
        Assert.Equal(pfx, File.Exists(Pfx) ? File.ReadAllBytes(Pfx) : null);
    }

    [Fact]
    public void ExpiredCertificatesRequireAnExplicitRotation()
    {
        using var original = RelayIdentity.Open(Folder, Address);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(original.Certificate.SubjectName, key, HashAlgorithmName.SHA256);
        foreach (var extension in original.Certificate.Extensions) request.CertificateExtensions.Add(extension);
        var now = DateTimeOffset.UtcNow;
        using var expired = request.CreateSelfSigned(now.AddYears(-1), now.AddDays(-1));
        var bytes = expired.ExportPkcs12(Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, original.Token);
        File.WriteAllBytes(Pfx, bytes);
        Assert.Throws<InvalidDataException>(() => RelayIdentity.Open(Folder, Address));
        Assert.Equal(bytes, File.ReadAllBytes(Pfx));
        Assert.Equal(original.Token, RelayIdentity.ReadToken(Key));
    }

    [Fact]
    public void AFileInsteadOfTheDirectoryIsNeverOverwritten()
    {
        File.WriteAllText(Folder, "occupied");
        Assert.Throws<IOException>(() => RelayIdentity.Open(Folder, Address));
        Assert.Equal("occupied", File.ReadAllText(Folder));
    }

    [Theory]
    [InlineData("host.key")]
    [InlineData("relay.pfx")]
    public void BusyFilesCauseAnErrorAndReopeningKeepsTheOriginal(string name)
    {
        using var original = RelayIdentity.Open(Folder, Address);
        using (File.Open(Path.Combine(Folder, name), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => RelayIdentity.Open(Folder, Address));
        using var reopened = RelayIdentity.Open(Folder, Address);
        Assert.Equal(original.Token, reopened.Token);
        Assert.Equal(original.Fingerprint, reopened.Fingerprint);
    }

    [Fact]
    public void TheHostKeyHasAStrictTextFormat()
    {
        var path = Path.Combine(_root.FullName, "import.key");
        File.WriteAllText(path, Sample);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        foreach (string ending in new[] { "", "\n", "\r\n" })
        {
            File.WriteAllText(path, Sample + ending);
            Assert.Equal(Sample, RelayIdentity.ReadToken(path));
        }
        foreach (string value in new[]
        {
            "", Sample[..^1], Sample + " ", Sample + "\n\n", Sample + "\r", Sample + "\0",
            Sample.ToLowerInvariant(), Sample[..^1] + "G", " " + Sample, "\uFEFF" + Sample, Sample + "\r\n\r\n"
        })
        {
            File.WriteAllText(path, value);
            var error = Assert.Throws<InvalidDataException>(() => RelayIdentity.ReadToken(path));
            Assert.DoesNotContain(Sample, error.ToString());
        }
    }

    [Fact]
    public void OperatorsCannotOpenExposedDirectoriesOrFiles()
    {
        using var original = RelayIdentity.Open(Folder, Address);
        foreach (string path in new[] { Folder, Key, Pfx })
        {
            bool directory = path == Folder;
            if (OperatingSystem.IsWindows())
            {
                var folder = new DirectoryInfo(Folder);
                var file = new FileInfo(path);
                FileSystemSecurity acl = directory ? folder.GetAccessControl() : file.GetAccessControl();
                Assert.True(acl.AreAccessRulesProtected);
                var rule = new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null),
                    FileSystemRights.Read, AccessControlType.Allow);
                acl.AddAccessRule(rule);
                if (directory) folder.SetAccessControl((DirectorySecurity)acl);
                else file.SetAccessControl((FileSecurity)acl);
                Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.Open(Folder, Address));
                acl.RemoveAccessRuleSpecific(rule);
                if (directory) folder.SetAccessControl((DirectorySecurity)acl);
                else file.SetAccessControl((FileSecurity)acl);
            }
            else
            {
                var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                if (directory) mode |= UnixFileMode.UserExecute;
                Assert.Equal(mode, File.GetUnixFileMode(path));
                File.SetUnixFileMode(path, mode | UnixFileMode.GroupRead);
                Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.Open(Folder, Address));
                if (path == Key) Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.ReadToken(path));
                File.SetUnixFileMode(path, mode);
            }
        }
        using var reopened = RelayIdentity.Open(Folder, Address);
        Assert.Equal(original.Fingerprint, reopened.Fingerprint);
    }

    [Fact]
    public void PublicEmptyDirectoryAndLinksAreRejectedBeforeWritingAnySecrets()
    {
        if (OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(Folder);
        File.SetUnixFileMode(Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite |
            UnixFileMode.UserExecute | UnixFileMode.OtherRead);
        Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.Open(Folder, Address));
        Assert.Empty(Directory.GetFileSystemEntries(Folder));
        File.SetUnixFileMode(Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var link = Directory.CreateSymbolicLink(Path.Combine(_root.FullName, "linked"), Folder);
        Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.Open(link.FullName, Address));
        Assert.Empty(Directory.GetFileSystemEntries(Folder));
        using var original = RelayIdentity.Open(Folder, Address);
        File.Move(Key, Key + ".original");
        File.CreateSymbolicLink(Key, Key + ".original");
        Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.ReadToken(Key));
        Assert.Throws<UnauthorizedAccessException>(() => RelayIdentity.Open(Folder, Address));
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Infrastructure.Workshop;

// The file version tracks raw bytes, including formatting. It is intentionally
// stricter than the typed pack checksum used for replay and multiplayer.
internal sealed class WorkshopFile(string path) : IWorkshopFile
{
    private static readonly JsonSerializerOptions Pretty = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        WriteIndented = true
    };
    private static readonly JsonSerializerOptions Compact = new(Pretty) { WriteIndented = false };
    private WorkshopDocument? _cache;

    public WorkshopDocument Read()
    {
        var bytes = ModFile.Bytes(path, WorkshopCatalog.MaxBytes);
        var version = Version(bytes);
        if (_cache?.Version != version) _cache = ModFile.Parse(bytes, version);
        return _cache;
    }

    private static string Version(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static byte[] Encode(WorkshopSource source)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(source, Pretty);
        if (bytes.Length <= WorkshopCatalog.MaxBytes) return bytes;
        bytes = JsonSerializer.SerializeToUtf8Bytes(source, Compact);
        if (bytes.Length > WorkshopCatalog.MaxBytes)
            throw new InvalidDataException($"Файл превышает предел {WorkshopCatalog.MaxBytes / 1024} КиБ.");
        return bytes;
    }

    public HallPack Compile(WorkshopSource source)
    {
        var pack = ModFile.Compile(source);
        _ = Encode(source);
        return pack;
    }

    public WorkshopDocument Save(WorkshopSource source, string expectedVersion)
    {
        var pack = ModFile.Compile(source);
        var bytes = Encode(source);
        // Two game processes editing one file must not both pass the version
        // check before either rename. No lock is held while the user is editing.
        string normalized = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        using var gate = new Mutex("botd-workshop-" + Version(Encoding.UTF8.GetBytes(normalized)),
            new NamedWaitHandleOptions { CurrentUserOnly = true });
        try
        {
            if (!gate.WaitOne(TimeSpan.FromMilliseconds(250)))
                throw new InvalidDataException("Другой редактор записывает файл. Повторите сохранение.");
        }
        catch (AbandonedMutexException) { /* Acquired. Recheck the file before replacing it. */ }
        try { Write(path, bytes, expectedVersion); }
        finally { gate.ReleaseMutex(); }
        return _cache = new WorkshopDocument(source, pack, Version(bytes));
    }

    public string SaveCopy(WorkshopSource source)
    {
        ModFile.Compile(source);
        var bytes = Encode(source);
        for (int n = 1; n <= 1000; n++)
        {
            string target = Path.ChangeExtension(path, $"copy-{n}.json");
            if (Path.Exists(target)) continue;
            Write(target, bytes, null);
            return target;
        }
        throw new InvalidDataException("Слишком много копий набора в папке.");
    }

    private static void Write(string target, byte[] bytes, string? expectedVersion)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, $".{Guid.NewGuid():N}.tmp");
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
            {
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            if (expectedVersion != null)
            {
                if (!File.Exists(target) || Version(ModFile.Bytes(target, WorkshopCatalog.MaxBytes)) != expectedVersion)
                    throw new InvalidDataException("Файл изменён извне. Сохраните копию или перечитайте файл.");
                var attributes = File.GetAttributes(target);
                if (attributes.HasFlag(FileAttributes.ReadOnly))
                    throw new InvalidDataException("Файл доступен только для чтения. Сохраните копию.");
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException("Для записи через ссылку откройте сам файл или сохраните копию.");
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
            }
            File.Move(temporary, target, overwrite: expectedVersion != null);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}

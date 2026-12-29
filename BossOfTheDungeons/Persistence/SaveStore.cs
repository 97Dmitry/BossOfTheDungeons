using System.Security.Cryptography;
using System.Text;

namespace BossOfTheDungeons.Persistence;

internal sealed record SavedRun(Campaign? Solo = null, PartyCampaign? Party = null);

internal sealed class SaveStore(string path)
{
    private const int MaxBytes = 4 * 1024 * 1024;
    public string FilePath { get; } = Path.GetFullPath(path);
    public string ChroniclePath => FilePath + ".chronicle.json";
    public static string DefaultPath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(root))
                throw new IOException("Нет папки данных пользователя. Укажите --save ПУТЬ или --no-save.");
            return Path.Combine(root, "BossOfTheDungeons", "run.v15.json");
        }
    }

    // Hold the name for the entire read/play/write cycle, even before the first save exists.
    public IDisposable OpenSession()
    {
        string path = OperatingSystem.IsWindows() ? FilePath.ToUpperInvariant() : FilePath;
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)));
        var options = new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = false };
        var handle = new Mutex(false, "BossOfTheDungeons." + id, options, out bool created);
        if (created) return handle;
        handle.Dispose();
        throw new IOException("Этот поход уже открыт. Укажите другой --save ПУТЬ или запустите с --no-save.");
    }

    public Campaign? Read() => ReadFile(FilePath, Replay.Read);
    public SavedRun? ReadForReview() => ReadFile(FilePath, input => Replay.ReadDocument(input, root =>
        root.ValueKind == System.Text.Json.JsonValueKind.Object && root.TryGetProperty(nameof(PartyReplay.Roster), out _)
            ? new SavedRun(Party: PartyReplay.Restore(root))
            : new SavedRun(Solo: Replay.Restore(root))));

    public PartyCampaign? ReadParty() => ReadFile(FilePath, PartyReplay.Read);
    public RunBook ReadChronicle() => ReadFile(ChroniclePath, RunBook.Read) ?? RunBook.Empty;

    private static T? ReadFile<T>(string path, Func<Stream, T> read) where T : class
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > MaxBytes) throw new InvalidDataException("Журнал слишком велик.");
            return read(stream);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Write(Campaign run) => Replace(FilePath, output => Replay.Write(output, run));
    public void WriteParty(PartyCampaign run) => Replace(FilePath, output => PartyReplay.Write(output, run));
    public void WriteChronicle(RunBook book) => Replace(ChroniclePath, book.Write);

    private static void Replace(string path, Action<Stream> write)
    {
        string directory = Path.GetDirectoryName(path) ?? throw new IOException("Неверный путь.");
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, Path.GetRandomFileName());
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                write(stream);
                if (stream.Length > MaxBytes) throw new InvalidDataException("Журнал слишком велик.");
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Storage.Json;

namespace BossOfTheDungeons.Storage.Files;

public sealed class SaveStore(string path) : ICampaignStore, IPartyStore, IHandoffStore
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
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("NetworkVersion", out _))
        {
            var journal = NetworkJournalJson.Parse(root);
            return new SavedRun(Party: journal.Restore(), Network: journal);
        }
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(nameof(PartyReplay.Roster), out _)
            ? new SavedRun(Party: PartyReplay.Restore(root))
            : new SavedRun(Solo: Replay.Restore(root));
    }));

    public NetworkJournal? ReadNetwork() => ReadFile(FilePath, NetworkJournalJson.Read);

    public PartyCampaign? ReadParty() => ReadFile(FilePath, PartyReplay.Read);
    public RunBook ReadChronicle() => ReadFile(ChroniclePath, RunBookJson.Read) ?? RunBook.Empty;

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

    public void CreateNetwork(NetworkJournal journal) => Replace(FilePath, output => NetworkJournalJson.Write(output, journal), overwrite: false);

    public void WriteNetwork(NetworkJournal journal)
    {
        // The room already replayed the accepted history and the candidate turn.
        // Recheck the envelope and require the exact persisted prefix below.
        var previous = ReadFile(FilePath, input => Replay.ReadDocument(input, NetworkJournalJson.Parse));
        if (previous == null)
        {
            CreateNetwork(journal);
            return;
        }
        if (previous.Revision == journal.Revision && previous.Digest == journal.Digest) return;
        if (!journal.CanReplace(previous))
            throw new InvalidDataException("Сетевой журнал перешёл другому хосту или изменился.");
        Replace(FilePath, output => NetworkJournalJson.Write(output, journal));
    }

    public void WriteParty(PartyCampaign run) => Replace(FilePath, output => PartyReplay.Write(output, run));
    public void WriteChronicle(RunBook book) => Replace(ChroniclePath, output => book.Write(output));

    private static void Replace(string path, Action<Stream> write, bool overwrite = true)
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
            File.Move(temporary, path, overwrite);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }
}

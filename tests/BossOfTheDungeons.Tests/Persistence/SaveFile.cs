namespace BossOfTheDungeons.Tests.Persistence;

// Each access opens a new store. A checkpoint must survive losing the writer and its cursor.
internal sealed class SaveFile : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-checkpoint-");
    internal SaveStore Store => new(Path.Combine(_folder.FullName, "run.sqlite"));

    internal static Campaign Reload(Campaign run)
    {
        using var file = new SaveFile();
        file.Store.Write(run);
        return file.Store.Read()!;
    }

    internal static RunBook Reload(RunBook book)
    {
        using var file = new SaveFile();
        file.Store.WriteChronicle(book);
        return file.Store.ReadChronicle();
    }

    public void Dispose() => _folder.Delete(true);
}

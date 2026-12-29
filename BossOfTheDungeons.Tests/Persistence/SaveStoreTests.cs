using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class SaveStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-");
    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void OnlyOneSessionMayOpenTheSamePathEvenBeforeTheFirstSave()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "run.json"));
        var same = new SaveStore(Path.Combine(_directory.FullName, ".", "run.json"));
        var other = new SaveStore(Path.Combine(_directory.FullName, "other.json"));
        using (store.OpenSession())
        {
            using var independent = other.OpenSession();
            var error = Assert.Throws<IOException>(() => same.OpenSession());
            Assert.Contains("--no-save", error.Message);
            Assert.Throws<IOException>(() => store.OpenSession());
        }
        using var resumed = same.OpenSession();
        Assert.Empty(_directory.EnumerateFiles());
    }

    [Fact]
    public void MissingFolderAndReplacementOfAnExistingSaveAreSupported()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "походы", "run.json"));
        Assert.Null(store.Read());
        var run = Campaign.Start("Ворон", CharacterClassEnum.Shadow, 72);
        store.Write(run);
        Assert.Equal(CampaignState.Camp, store.Read()!.State);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        store.Write(run);
        Assert.Equal(CampaignState.Fighting, store.Read()!.State);
        Assert.Single(_directory.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void FailedReplacementCleansUpTheTemporaryFile()
    {
        var destination = _directory.CreateSubdirectory("run.json");
        var store = new SaveStore(destination.FullName);
        var run = Campaign.Start("Ворон", CharacterClassEnum.Shadow, 72);
        var error = Record.Exception(() => store.Write(run));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.True(Directory.Exists(destination.FullName));
        Assert.Empty(_directory.EnumerateFiles());
    }

    [Fact]
    public void PartialSaveIsNeverDeletedOrOverwrittenOnRead()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "run.json"));
        const string incomplete = """{"Version":1,"Name":""";
        File.WriteAllText(store.FilePath, incomplete);
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Equal(incomplete, File.ReadAllText(store.FilePath));
    }

    [Theory]
    [InlineData("\"Version\":1,", "\"Version\":2,")]
    [InlineData("\"Seed\":7,", "")]
    [InlineData("\"Attempts\":[", "\"Attempts\":[null,")]
    [InlineData("\"Enemies\":[]", "\"Enemies\":[\"Unknown\"]")]
    [InlineData("\"Skills\":[]", "\"Skills\":null")]
    [InlineData("\"Achievements\":[]", "\"Achievements\":[],\"Achievements\":[]")]
    public void UnsupportedOrMalformedChronicleStaysOnDisk(string part, string replacement)
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "run.json"));
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        store.Write(run);
        store.WriteChronicle(RunBook.Empty.Record(run));
        string valid = File.ReadAllText(store.ChroniclePath);
        Assert.DoesNotContain("Actions", valid);
        Assert.DoesNotContain(store.FilePath, valid);
        Assert.Contains(part, valid);
        string broken = valid.Replace(part, replacement);
        File.WriteAllText(store.ChroniclePath, broken);
        Assert.Throws<InvalidDataException>(store.ReadChronicle);
        var archive = new RunArchive(store);
        archive.Retry();
        Assert.NotNull(archive.Error);
        Assert.Equal(broken, File.ReadAllText(store.ChroniclePath));
        Assert.Equal(run.AttemptId, store.Read()!.AttemptId);
    }

    [Fact]
    public void OversizedFileIsRefusedBeforeParsing()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "run.json"));
        using (var file = File.Create(store.FilePath)) file.SetLength(4 * 1024 * 1024 + 1);
        var error = Assert.Throws<InvalidDataException>(store.Read);
        Assert.Contains("велик", error.Message);
    }
}

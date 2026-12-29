namespace BossOfTheDungeons.Tests.Interface;

internal static class ExampleSave
{
    public static MemoryCampaignStore Open(string file)
    {
        string? root = AppContext.BaseDirectory;
        while (root != null && !File.Exists(Path.Combine(root, "BossOfTheDungeons.sln")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        var path = Path.Combine(root, "tests", "BossOfTheDungeons.Tests", "Fixtures", file);
        return new MemoryCampaignStore { Journal = File.ReadAllBytes(path) };
    }
}

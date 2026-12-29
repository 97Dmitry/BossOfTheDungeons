using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Tests.Interface;

internal static class ExampleSave
{
    public static SaveStore Open(string file)
    {
        string? root = AppContext.BaseDirectory;
        while (root != null && !File.Exists(Path.Combine(root, "BossOfTheDungeons.sln")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        return new SaveStore(Path.Combine(root, "docs", "development", "examples", file));
    }
}

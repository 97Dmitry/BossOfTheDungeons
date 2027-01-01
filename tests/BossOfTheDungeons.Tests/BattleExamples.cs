namespace BossOfTheDungeons.Tests;

internal static class BattleExamples
{
    public static string PathTo(string name)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BossOfTheDungeons.sln")))
            root = root.Parent;
        Assert.NotNull(root);
        return Path.Combine(root.FullName, "examples", $"{name}.botd");
    }
}

namespace BossOfTheDungeons.Tests;

public class DocumentationTests
{
    [Fact]
    public void AgentInstructionsLinkToTheWritingGuide()
    {
        string root = RepositoryRoot();
        string guide = Path.Combine(root, "docs", "development", "writing.md");
        Assert.Contains(guide, LocalLinks(Path.Combine(root, "AGENTS.md")));
    }

    [Fact]
    public void EveryPageAndScreenshotIsReachableFromTheHandbook()
    {
        string root = RepositoryRoot();
        string docs = Path.Combine(root, "docs");
        string index = Path.Combine(docs, "README.md");
        Assert.Equal(index, Assert.Single(Directory.EnumerateFiles(docs)));

        HashSet<string> visited = [];
        Queue<string> pages = new();
        pages.Enqueue(index);
        while (pages.TryDequeue(out string? page))
        {
            if (!visited.Add(page)) continue;
            foreach (string target in LocalLinks(page))
            {
                if (!target.StartsWith(docs + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
                if (target.EndsWith(".md", StringComparison.Ordinal)) pages.Enqueue(target);
                else visited.Add(target);
            }
        }
        foreach (string path in Directory.EnumerateFiles(docs, "*", SearchOption.AllDirectories))
        {
            Assert.True(visited.Contains(path), $"Нет перехода из docs/README.md: {path}");
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                string folder = Path.GetDirectoryName(path)!;
                Assert.Equal("images", Path.GetFileName(folder));
                Assert.NotEqual(docs, Path.GetDirectoryName(folder));
            }
        }
        string[] entryPoints = LocalLinks(Path.Combine(root, "README.md")).ToArray();
        Assert.Contains(index, entryPoints);
    }

    private static string RepositoryRoot()
    {
        string? root = AppContext.BaseDirectory;
        while (root != null && !File.Exists(Path.Combine(root, "BossOfTheDungeons.sln")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        return root;
    }

    // The handbook uses relative inline links. No network requests or generated site required.
    private static IEnumerable<string> LocalLinks(string page)
    {
        bool code = false;
        foreach (string line in File.ReadLines(page))
        {
            if (line.StartsWith("```", StringComparison.Ordinal)) code = !code;
            if (code) continue;
            string prose = string.Concat(line.Split('`').Where((_, i) => i % 2 == 0));
            Assert.False(prose.Contains("![]("), $"Нужна подпись к изображению: {page}");
            foreach (string tail in prose.Split("](").Skip(1))
            {
                string link = tail.Split(')', '#')[0];
                if (link.Length == 0 || link.Contains("://")) continue;
                string target = Path.GetFullPath(link, Path.GetDirectoryName(page)!);
                Assert.True(File.Exists(target) || Directory.Exists(target), $"{page}: {link}");
                yield return target;
            }
        }
    }
}

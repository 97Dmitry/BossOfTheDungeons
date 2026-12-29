using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Infrastructure.Persistence;

public static class PGliteLicenses
{
    public static void Write(TextWriter output)
    {
        foreach (var (component, resource) in new[]
        {
            ("PGlite", "PGlite.License"), ("PostgreSQL", "PostgreSQL.License"), ("Node.js", "Node.License")
        })
        {
            using var input = typeof(PGliteLicenses).Assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(input);
            output.WriteLine(component);
            output.WriteLine(reader.ReadToEnd());
        }
    }
}

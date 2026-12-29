using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace BossOfTheDungeons.Tests.Architecture;

// The project graph controls what may be compiled. Metadata also catches
// references introduced by a shared target, a package or a direct DLL import.
public sealed class DependencyTests
{
    private const string Game = "BossOfTheDungeons";
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Domain"] = [],
        ["Application"] = ["Domain"],
        ["PGlite"] = [],
        ["Replays"] = ["Domain"],
        ["Storage"] = ["Application", "Domain", "PGlite", "Replays"],
        ["Postgres"] = ["Application", "Domain"],
        ["ExpeditionHost"] = ["Application", "Domain", "Postgres", "Replays", "Server", "Transport"],
        ["Presentation"] = ["Application", "Domain"],
        ["Transport"] = [],
        ["Relay"] = ["Transport"],
        ["RelayHost"] = ["Relay"],
        ["Server"] = ["Application", "Domain", "Transport"],
        ["Client"] = ["Application", "Transport"],
        ["Cli"] = ["Application", "Client", "Domain", "PGlite", "Presentation", "Relay", "Replays", "Server", "Storage", "Transport"]
    };

    private static string AssemblyName(string module) => module == "Cli" ? Game : $"{Game}.{module}";

    private static DirectoryInfo Root()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, $"{Game}.sln"))) root = root.Parent;
        return Assert.IsType<DirectoryInfo>(root);
    }

    [Fact]
    public void EveryProductionProjectHasExplicitDependenciesAndOnlyTestFriends()
    {
        var root = Root();
        var projects = new DirectoryInfo(Path.Combine(root.FullName, "src"))
            .EnumerateFiles("*.csproj", SearchOption.AllDirectories)
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p.Name));
        Assert.Equal(Allowed.Keys.Select(AssemblyName).Order(), projects.Keys.Order());
        var settings = XDocument.Load(Path.Combine(root.FullName, "Directory.Build.props"));
        Assert.Equal("true", Assert.Single(settings.Descendants("DisableTransitiveProjectReferences")).Value);
        foreach (var (module, dependencies) in Allowed)
        {
            var project = XDocument.Load(projects[AssemblyName(module)].FullName);
            IEnumerable<string> Includes(string item) =>
                project.Descendants(item).Select(e => e.Attribute("Include")!.Value);
            Assert.Equal(dependencies.Select(AssemblyName).Order(), Includes("ProjectReference")
                .Select(p => Path.GetFileNameWithoutExtension(p)).Order());
            Assert.Equal(module is "Server" or "Relay" ? ["Microsoft.AspNetCore.App"] : Array.Empty<string>(), Includes("FrameworkReference"));
            string[] packages = module switch
            {
                "Client" => ["Microsoft.AspNetCore.SignalR.Client", "Polly.Core"],
                "Server" => ["FluentValidation"],
                "Postgres" => ["Dapper", "Npgsql"],
                "ExpeditionHost" =>
                [
                    "Microsoft.AspNetCore.OpenApi", "OpenTelemetry.Extensions.Hosting",
                    "OpenTelemetry.Instrumentation.AspNetCore", "OpenTelemetry.Exporter.OpenTelemetryProtocol"
                ],
                _ => []
            };
            Assert.Equal(packages.Order(), Includes("PackageReference").Order());
            Assert.All(Includes("InternalsVisibleTo"), name =>
                Assert.Contains(name, new[] { $"{Game}.Tests", $"{Game}.Domain.Tests", $"{Game}.Simulation.Tests", $"{Game}.TestSupport" }));
        }
    }

    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("PGlite")]
    [InlineData("Storage")]
    [InlineData("Replays")]
    [InlineData("Transport")]
    [InlineData("Presentation")]
    [InlineData("Client")]
    [InlineData("Relay")]
    [InlineData("RelayHost")]
    [InlineData("Server")]
    [InlineData("Cli")]
    public void CompiledModulesRespectLayerBoundaries(string module)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, $"{AssemblyName(module)}.dll"));
        using var image = new PEReader(stream);
        var metadata = image.GetMetadataReader();
        var assemblies = metadata.AssemblyReferences
            .Select(h => metadata.GetString(metadata.GetAssemblyReference(h).Name)).ToArray();
        foreach (string reference in assemblies.Where(name => name.StartsWith(Game, StringComparison.Ordinal)))
            Assert.Contains(reference, Allowed[module].Select(AssemblyName));

        if (module is not ("Server" or "Relay"))
            Assert.DoesNotContain(assemblies, name => name.StartsWith("Microsoft.AspNetCore.Server", StringComparison.Ordinal));
        if (module is "Cli" or "RelayHost" or "Client" or "Server" or "Relay" or "Transport") return;

        Assert.DoesNotContain(assemblies, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || name.StartsWith("System.Net.", StringComparison.Ordinal));
        if (module is not ("Storage" or "PGlite" or "Replays")) Assert.DoesNotContain("System.Text.Json", assemblies);
        if (module != "Presentation") Assert.DoesNotContain("System.Console", assemblies);
        if (module == "PGlite") return;
        Assert.DoesNotContain("System.Diagnostics.Process", assemblies);
        if (module == "Storage") return;

        var types = metadata.TypeReferences.Select(h => metadata.GetTypeReference(h))
            .Select(t => $"{metadata.GetString(t.Namespace)}.{metadata.GetString(t.Name)}").ToHashSet();
        foreach (string type in new[] { "File", "FileInfo", "FileStream", "Directory", "DirectoryInfo", "Path", "FileSystemWatcher" })
            Assert.DoesNotContain($"System.IO.{type}", types);
        if (module == "Domain") Assert.DoesNotContain("System.Random", types);
    }
}

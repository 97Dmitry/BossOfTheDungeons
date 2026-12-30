using NetArchTest.Rules;

namespace BossOfTheDungeons.Tests.Architecture;

// Check the compiled adapters inside the shared assembly. A new project is not
// required just to keep the SQL driver, HTTP client and multiplayer independent.
public sealed class AdapterTests
{
    private const string Root = "BossOfTheDungeons.Infrastructure.";
    private const string Persistence = Root + "Persistence";
    private const string Multiplayer = Root + "Multiplayer";
    private const string Watch = Root + "Watch";

    [Theory]
    [InlineData(Persistence, Multiplayer, Watch, "BossOfTheDungeons.Relay", "Microsoft.AspNetCore", "System.Net.Http")]
    [InlineData(Multiplayer, Persistence, Watch, "BossOfTheDungeons.Contracts.Watch", "Polly", "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite")]
    [InlineData(Watch, Persistence, Multiplayer, "BossOfTheDungeons.Relay", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite")]
    [InlineData(Persistence + ".Model", "BossOfTheDungeons.Domain", "BossOfTheDungeons.Application",
        "BossOfTheDungeons.Contracts", Persistence + ".Serialization")]
    [InlineData(Persistence + ".Serialization", Persistence + ".Model", "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite", "System.IO.File", "System.Diagnostics.Process")]
    [InlineData(Multiplayer + ".Client", Multiplayer + ".Hosting", "Microsoft.AspNetCore.Server")]
    [InlineData(Multiplayer + ".Hosting", Multiplayer + ".Client", "Microsoft.AspNetCore.SignalR.Client")]
    public void AdaptersAreIndependent(string scope, params string[] forbidden)
    {
        var matching = Types.InAssembly(typeof(SaveStore).Assembly).That().ResideInNamespaceStartingWith(scope);
        Assert.NotEmpty(matching.GetTypes());
        var result = matching.ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        Assert.True(result.IsSuccessful, $"{scope}: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}

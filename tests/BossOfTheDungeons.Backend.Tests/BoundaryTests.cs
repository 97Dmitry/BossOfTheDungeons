using System.Net;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;
using BossOfTheDungeons.Infrastructure.Watch;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using NetArchTest.Rules;
using ServerProgram = BossOfTheDungeons.ExpeditionHost.Program;

namespace BossOfTheDungeons.Backend.Tests;

public sealed class BoundaryTests
{
    [Theory]
    [InlineData("Api", "Infrastructure", "Operations", "Npgsql", "Dapper")]
    [InlineData("Operations", "Infrastructure", "Api", "Npgsql", "Dapper")]
    [InlineData("Infrastructure", "Api", "Operations", "Microsoft.AspNetCore", "FluentValidation")]
    public void ServerAdaptersDependOnApplicationPorts(string module, string first, string second, params string[] forbidden)
    {
        const string root = "BossOfTheDungeons.ExpeditionHost.";
        var types = Types.InAssembly(typeof(ServerProgram).Assembly).That().ResideInNamespaceStartingWith(root + module);
        Assert.NotEmpty(types.GetTypes());
        var result = types.ShouldNot().HaveDependencyOnAny([root + first, root + second, .. forbidden]).GetResult();
        Assert.True(result.IsSuccessful, $"{module}: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void TheDeployedApiHasNoDependencyOnTheGameExecutablePresentationOrLocalStorage()
    {
        var host = typeof(ServerProgram).Assembly;
        Assert.Same(host, typeof(WatchDatabase).Assembly);
        Assert.Equal(["Watch.schema.sql"], host.GetManifestResourceNames().Where(name => name.EndsWith(".sql", StringComparison.Ordinal)));
        string[] allowed = ["BossOfTheDungeons.Domain", "BossOfTheDungeons.Application", "BossOfTheDungeons.Contracts"];
        var dependencies = host.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.DoesNotContain(dependencies, name => name == "Microsoft.Data.Sqlite" ||
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        var modules = dependencies.Where(name => name.StartsWith("BossOfTheDungeons", StringComparison.Ordinal));
        Assert.Equal(allowed.Order(), modules.Order());
    }

    [Fact]
    public void TheGameClientAndSharedContractsDoNotPullInServerDependencies()
    {
        foreach (var assembly in new[] { typeof(WatchClient).Assembly, typeof(WatchProtocol).Assembly })
        {
            var dependencies = assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.DoesNotContain(dependencies, name => name is "BossOfTheDungeons.ExpeditionHost" or "Npgsql"
                or "Dapper" or "FluentValidation" or "Microsoft.AspNetCore.OpenApi");
            Assert.DoesNotContain("Watch.schema.sql", assembly.GetManifestResourceNames());
        }
    }

    [Theory]
    [InlineData("http://server.example")]
    [InlineData("https://player@example.org")]
    [InlineData("https://example.org/room")]
    [InlineData("https://example.org/?password=abc")]
    [InlineData("https://example.org/#host")]
    [InlineData("ftp://127.0.0.1")]
    public void ClientRejectsUnsafeOriginsBeforeSendingAnyCredentials(string address) =>
        Assert.Throws<ArgumentException>(() => new WatchClient(new Uri(address), new string('A', 64)));

    [Fact]
    public async Task ClientRetriesTheExactSameSubmissionAndNeverFollowsRedirectsOrRetriesConflicts()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder(["--urls", "http://127.0.0.1:0"]);
        await using var app = builder.Build();
        var bodies = new List<byte[]>();
        var headers = new List<string>();
        var day = new DateOnly(2026, 12, 31);
        var attempt = Guid.NewGuid();
        int redirects = 0;
        app.MapGet("/outside", () => { redirects++; return new Profile("Тень"); });
        app.MapGet(WatchProtocol.Profile, () => Results.Redirect("/outside"));
        app.MapGet(WatchProtocol.Today, (HttpContext context) =>
            new Assignment(day, 1, context.Request.Headers.Authorization.ToString(), [], 512, 24));
        app.MapPost(WatchProtocol.Entries, async (HttpContext context) =>
        {
            using var buffer = new MemoryStream();
            await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
            bodies.Add(buffer.ToArray());
            headers.Add(context.Request.Headers.Authorization.ToString());
            return bodies.Count switch
            {
                1 => Results.StatusCode(503),
                2 => Results.Ok(new Receipt(attempt, day, "Rejected", null)),
                3 => Results.Ok(new Receipt(Guid.NewGuid(), day, "Rejected", null)),
                _ => Results.Conflict()
            };
        });
        await app.StartAsync(token);
        var key = new string('F', 64);
        using var client = new WatchClient(new Uri(app.Urls.Single()), key);
        var entry = new EntryRequest(day, attempt, [1]);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.ProfileAsync(token));
        Assert.Equal(0, redirects);
        Assert.Empty((await client.TodayAsync(token)).HeroClass);
        var receipt = await client.SubmitAsync(entry, token);
        Assert.Equal("Rejected", receipt.State);
        Assert.Equal(2, bodies.Count);
        Assert.Equal(bodies[0], bodies[1]);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.SubmitAsync(entry, token));
        var conflict = await Assert.ThrowsAsync<HttpRequestException>(() => client.SubmitAsync(entry, token));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(4, bodies.Count);
        Assert.All(headers, header => Assert.Equal("Bearer " + key, header));
        await app.StopAsync(token);
    }
}

using System.Net;
using BossOfTheDungeons.Client.Watch;
using BossOfTheDungeons.Postgres;
using BossOfTheDungeons.Transport.Watch;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using ServerProgram = BossOfTheDungeons.ExpeditionHost.Program;

namespace BossOfTheDungeons.Backend.Tests;

public sealed class BoundaryTests
{
    [Fact]
    public void TheDeployedApiHasNoDependencyOnTheGameExecutablePresentationOrLocalStorage()
    {
        foreach (var assembly in new[] { typeof(WatchDatabase).Assembly, typeof(ServerProgram).Assembly })
        {
            string[] modules = assembly == typeof(WatchDatabase).Assembly ? ["Application", "Domain"]
                : ["Application", "Domain", "Replays", "Transport", "Server", "Postgres"];
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name!.StartsWith("BossOfTheDungeons", StringComparison.Ordinal))
                    Assert.Contains(reference.Name, modules.Select(module => "BossOfTheDungeons." + module));
                if (assembly == typeof(WatchDatabase).Assembly)
                    Assert.False(reference.Name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
            }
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

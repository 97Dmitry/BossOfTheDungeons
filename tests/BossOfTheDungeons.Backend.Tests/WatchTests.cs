using System.Net.Http.Json;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;
using BossOfTheDungeons.Infrastructure.Watch;
using BossOfTheDungeons.Infrastructure.Workshop;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Npgsql;
using ServerProgram = BossOfTheDungeons.ExpeditionHost.Program;

namespace BossOfTheDungeons.Backend.Tests;

public sealed class WatchTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2026, 12, 29);
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
    }

    private static async Task<string> Register(IWatchAccounts db, string name)
    {
        var key = RandomNumberGenerator.GetHexString(64);
        Assert.True(await db.RegisterAsync(name, SHA256.HashData(Encoding.ASCII.GetBytes(key)), Token));
        return key;
    }

    private static async Task<WebApplication> Start(string database)
    {
        var host = ServerProgram.Build(["--urls", "http://127.0.0.1:0", "--Logging:LogLevel:Default", "Warning"],
            database, new Clock());
        await host.StartAsync(Token);
        return host;
    }

    private static Campaign Play(DailyWatch day, bool followRecommendedRoute)
    {
        var run = Campaign.Start("Дозор", day.HeroClass, day.Seed);
        while (!DailyWatch.Finished(run))
        {
            if (run.Battle is not { } battle)
            {
                var route = run.Depth == DailyWatch.Target ? Route.Boss :
                    followRecommendedRoute ? day.Order[run.Cleared] : Route.Shelter;
                Assert.True(run.Play(new Decision.Enter(route)));
                continue;
            }

            var target = battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
            Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
        }
        return run;
    }

    [Theory]
    [InlineData("", "127.0.0.1")]
    [InlineData("192.0.2.1", "127.0.0.1")]
    [InlineData("127.0.0.1", "192.0.2.50")]
    public async Task OnlyTheConfiguredProxyCanForwardOneClientAddress(string proxy, string expected)
    {
        await using var app = ServerProgram.Build(
            ["--urls", "http://127.0.0.1:0", "--Watch:TrustedProxy", proxy], await fixture.NewDatabase(), new Clock());
        app.MapGet("/test/address", (HttpContext http) => http.Connection.RemoteIpAddress!.ToString());
        await app.StartAsync(Token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.99, 192.0.2.50");
        Assert.Equal(expected, await client.GetStringAsync("/test/address", Token));
        await app.StopAsync(Token);
    }

    [Fact]
    public async Task RestartPreservesPrivateReceiptsAndRetriesCountThePlayerOnce()
    {
        string database = await fixture.NewDatabase();
        var run = Play(new DailyWatch(Day), followRecommendedRoute: false);
        var request = new EntryRequest(Day, run.AttemptId, DecisionCodec.Encode(run.History));
        await using var operatorPool = NpgsqlDataSource.Create(database);
        var accounts = new WatchAccounts(operatorPool);
        string key;
        await using (var app = await Start(database))
        {
            key = await Register(accounts, "Сокол");
            Uri address = new(app.Urls.Single());
            using var raw = new HttpClient { BaseAddress = address };
            using var client = new WatchClient(address, key);
            Assert.Equal("Healthy", await raw.GetStringAsync("/health/ready", Token));
            using var contract = JsonDocument.Parse(await raw.GetStringAsync("/openapi/v1.json", Token));
            var paths = contract.RootElement.GetProperty("paths");
            Assert.True(paths.GetProperty(WatchProtocol.Entries).GetProperty("post")
                .GetProperty("security")[0].TryGetProperty("WatchKey", out _));
            Assert.False(paths.GetProperty(WatchProtocol.Today).GetProperty("get").TryGetProperty("security", out _));
            Assert.Equal("bearer", contract.RootElement.GetProperty("components").GetProperty("securitySchemes")
                .GetProperty("WatchKey").GetProperty("scheme").GetString());
            Assert.Equal(Day, (await client.TodayAsync(Token)).Day);
            Assert.Equal("Сокол", (await client.ProfileAsync(Token)).Player);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await raw.PostAsJsonAsync(WatchProtocol.Entries, request, Token)).StatusCode);

            var receipt = await client.SubmitAsync(request, Token);
            Assert.Equal("Verified", receipt.State);
            Assert.Equal(run.Cleared, receipt.Result!.Floors);
            Assert.Equal(run.ElapsedTicks, receipt.Result.Ticks);
            Assert.Equal(receipt, await client.SubmitAsync(request, Token));
            var conflict = await Assert.ThrowsAsync<HttpRequestException>(() =>
                client.SubmitAsync(request with { Decisions = "[]"u8.ToArray() }, Token));
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            var board = await client.LeadersAsync(null, Token);
            Assert.Equal("Сокол", Assert.Single(board.Leaders).Player);
            Assert.Equal(receipt.Result.Damage, board.Damage);

            raw.DefaultRequestHeaders.Authorization = new("Bearer", await Register(accounts, "Ива"));
            Assert.Equal(HttpStatusCode.NotFound,
                (await raw.GetAsync($"{WatchProtocol.Entries}/{request.Attempt:D}", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await raw.PostAsJsonAsync(WatchProtocol.Entries,
                request with { Attempt = Guid.Empty }, Token)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await raw.GetAsync(WatchProtocol.Leaders + "?limit=51", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await raw.PostAsJsonAsync(WatchProtocol.Entries,
                new { request.Day, request.Attempt, request.Decisions, Points = 99999 }, Token)).StatusCode);
            await app.StopAsync(Token);
        }
        await using var restarted = await Start(database);
        using var reconnected = new WatchClient(new Uri(restarted.Urls.Single()), key);
        Assert.Equal("Verified", (await reconnected.SubmitAsync(request, Token)).State);
        Assert.Equal(1, (await reconnected.LeadersAsync(Day, Token)).Participants);
        Assert.True(await accounts.RevokeAsync("Сокол", Token));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => reconnected.ProfileAsync(Token));
        await restarted.StopAsync(Token);
    }

    [Fact]
    public async Task CompletedWorkshopJournalCannotScoreInTheOfficialWatch()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BossOfTheDungeons.sln"))) root = root.Parent;
        var pack = ModFile.Read(Path.Combine(root!.FullName, "examples", "two-doors.json"));
        var trial = new WorkshopRun(pack, 37);
        while (!trial.Battle.Over) Assert.True(trial.Play(Command.Attack(SkillId.Basic)));
        Assert.True(trial.Take("mint"));
        var journal = trial.Journal;
        Assert.True(journal.Restore(pack).Finished);
        var request = new EntryRequest(Day, Guid.NewGuid(), WorkshopRecording.Encode(journal));

        string database = await fixture.NewDatabase();
        await using var app = await Start(database);
        await using var pool = NpgsqlDataSource.Create(database);
        string key = await Register(new WatchAccounts(pool), "Кузнец");
        using var client = new WatchClient(new Uri(app.Urls.Single()), key);
        var receipt = await client.SubmitAsync(request, Token);
        Assert.Equal("Rejected", receipt.State);
        Assert.Null(receipt.Result);
        var board = await client.LeadersAsync(Day, Token);
        Assert.Empty(board.Leaders);
        Assert.Equal(0, board.Participants);
        Assert.Equal(0, board.Damage);
        await app.StopAsync(Token);
    }

    [Fact]
    public async Task ConcurrentRetriesCreateOneJobAndCancellationLeavesItPending()
    {
        await using var pool = NpgsqlDataSource.Create(await fixture.NewDatabase());
        var db = new WatchDatabase(pool);
        var accounts = new WatchAccounts(pool);
        await Task.WhenAll(WatchDatabase.InitializeAsync(pool, Token), WatchDatabase.InitializeAsync(pool, Token));
        await Register(accounts, "Караул");
        var entry = new Submission("Караул", Guid.NewGuid(), Day, "[]"u8.ToArray());
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => db.AdmitAsync(entry, Day, Token)));
        Assert.Single(replies, r => r.Outcome == Admission.Created);
        Assert.Equal(7, replies.Count(r => r.Outcome == Admission.Duplicate));
        Assert.Equal(Admission.Duplicate, (await db.AdmitAsync(entry, Day.AddDays(1), Token)).Outcome);
        Assert.Equal(Admission.Expired, (await db.AdmitAsync(entry with { Attempt = Guid.NewGuid() }, Day.AddDays(1), Token)).Outcome);
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            db.ProcessOneAsync(_ => throw new OperationCanceledException(), Token));
        Assert.Equal(ReceiptState.Pending, (await db.LookupAsync(entry.Player, entry.Attempt, Token))!.State);
        var service = new WatchService(db, new Clock(), DecisionCodec.Decode);
        Assert.Equal(VerificationStep.Rejected, await service.ProcessNextAsync(Token));
        Assert.Equal(ReceiptState.Rejected, (await service.ReceiptAsync(entry.Player, entry.Attempt, Token))!.State);
        Assert.Empty((await service.LeadersAsync(null, 10, Token)).Leaders);
        Assert.True(await accounts.RevokeAsync(entry.Player, Token));
        Assert.Equal(Admission.Disabled, (await service.SubmitAsync(entry, Token)).Outcome);
    }

    [Fact]
    public async Task ConcurrentWorkersCountEachAttemptOnceAndIncludeDamageBeyondTheLeaderboardLimit()
    {
        var connection = await fixture.NewDatabase();
        await using var pool = NpgsqlDataSource.Create(connection);
        var db = new WatchDatabase(pool);
        var accounts = new WatchAccounts(pool);
        await WatchDatabase.InitializeAsync(pool, Token);
        foreach (var name in new[] { "Ива", "Лис", "Ворон", "Крот" })
        {
            await Register(accounts, name);
            for (byte i = 1; i <= 3; i++)
            {
                var outcome = await db.AdmitAsync(new(name, Guid.NewGuid(), Day, [i]), Day, Token);
                Assert.Equal(Admission.Created, outcome.Outcome);
            }
            Assert.Equal(Admission.Full,
                (await db.AdmitAsync(new(name, Guid.NewGuid(), Day, [4]), Day, Token)).Outcome);
        }
        var processedAttempts = new System.Collections.Concurrent.ConcurrentDictionary<Guid, bool>();
        async Task ProcessPendingEntries()
        {
            while (await db.ProcessOneAsync(job =>
            {
                Assert.True(processedAttempts.TryAdd(job.Attempt, true), $"Workers processed attempt {job.Attempt} twice.");
                int seals = job.Payload[0];
                return new WatchScore(4, seals, 30, 40_969 + seals * 1_000, 4 + seals);
            }, Token) == VerificationStep.Verified) { }
        }
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ProcessPendingEntries()));
        Assert.Equal(12, processedAttempts.Count);
        var topOne = await db.LeadersAsync(Day, 1, Token);
        Assert.Equal(4, topOne.Participants);
        Assert.Equal(28, topOne.Damage);
        Assert.Equal(43_969, Assert.Single(topOne.Leaders).Points);
        Assert.Equal(0, (await db.LeadersAsync(Day.AddDays(1), 5, Token)).Damage);
        await using var sql = new NpgsqlConnection(connection);
        await sql.OpenAsync(Token);
        await using var query = new NpgsqlCommand("SELECT count(payload) FROM watch.entries", sql);
        Assert.Equal(0L, await query.ExecuteScalarAsync(Token));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HighestDamageSurvivesAHigherScoreInEitherSubmissionOrder(bool damageFirst)
    {
        await using var pool = NpgsqlDataSource.Create(await fixture.NewDatabase());
        var db = new WatchDatabase(pool);
        var accounts = new WatchAccounts(pool);
        await WatchDatabase.InitializeAsync(pool, Token);
        await Register(accounts, "Сокол");
        var seals = new WatchScore(3, 3, 31, 33_968, 6);
        var speed = new WatchScore(4, 0, 25, 40_974, 4);
        foreach (var score in damageFirst ? new[] { seals, speed } : [speed, seals])
        {
            await db.AdmitAsync(new("Сокол", Guid.NewGuid(), Day, [1]), Day, Token);
            Assert.Equal(VerificationStep.Verified, await db.ProcessOneAsync(_ => score, Token));
        }
        var board = await db.LeadersAsync(Day, 10, Token);
        var player = Assert.Single(board.Leaders);
        Assert.Equal(40_974, player.Points);
        Assert.Equal(0, player.Seals);
        Assert.Equal(4, player.Floors);
        Assert.Equal(6, player.Damage);
        Assert.Equal(6, board.Damage);
    }

    [Fact]
    public async Task ThirdVerifierFaultFailsOnlyThatAttemptWithoutAwardingDamage()
    {
        string connection = await fixture.NewDatabase();
        await using var pool = NpgsqlDataSource.Create(connection);
        var db = new WatchDatabase(pool);
        var accounts = new WatchAccounts(pool);
        await WatchDatabase.InitializeAsync(pool, Token);
        await Register(accounts, "Лис");
        var faultingEntry = new Submission("Лис", Guid.NewGuid(), Day, [1]);
        await db.AdmitAsync(faultingEntry, Day, Token);
        static WatchScore? Fault(Submission _) => throw new ArithmeticException();
        Assert.Equal(VerificationStep.Deferred, await db.ProcessOneAsync(Fault, Token));
        Assert.Equal(ReceiptState.Pending, (await db.LookupAsync(faultingEntry.Player, faultingEntry.Attempt, Token))!.State);

        await using var sql = new NpgsqlConnection(connection);
        await sql.OpenAsync(Token);
        // Move the persisted deadline so the retry is due regardless of how long the preceding query took.
        async Task RescheduleFaultingEntry(string offset)
        {
            await using var cmd = new NpgsqlCommand(
                "UPDATE watch.entries SET available=clock_timestamp()+$1::interval WHERE attempt=$2", sql);
            cmd.Parameters.Add(new NpgsqlParameter { Value = offset });
            cmd.Parameters.Add(new NpgsqlParameter { Value = faultingEntry.Attempt });
            await cmd.ExecuteNonQueryAsync(Token);
        }
        await RescheduleFaultingEntry("1 hour");
        await db.AdmitAsync(faultingEntry with { Attempt = Guid.NewGuid() }, Day, Token);
        Assert.Equal(VerificationStep.Verified, await db.ProcessOneAsync(job =>
            job.Attempt == faultingEntry.Attempt ? Fault(job) : new WatchScore(1, 0, 20, 10_979, 1), Token));
        await RescheduleFaultingEntry("-1 hour");
        Assert.Equal(VerificationStep.Deferred, await db.ProcessOneAsync(Fault, Token));
        await RescheduleFaultingEntry("-1 hour");
        Assert.Equal(VerificationStep.Failed, await db.ProcessOneAsync(Fault, Token));
        Assert.Equal(VerificationStep.Empty, await db.ProcessOneAsync(Fault, Token));
        Assert.Equal(ReceiptState.Failed, (await db.LookupAsync(faultingEntry.Player, faultingEntry.Attempt, Token))!.State);
        Assert.Equal(1, (await db.LeadersAsync(Day, 1, Token)).Damage);
    }

    [Fact]
    public async Task RejectedRunsLeaveTheNextValidSubmissionEligible()
    {
        await using var pool = NpgsqlDataSource.Create(await fixture.NewDatabase());
        var db = new WatchDatabase(pool);
        var accounts = new WatchAccounts(pool);
        await WatchDatabase.InitializeAsync(pool, Token);
        await Register(accounts, "Ива");
        var service = new WatchService(db, new Clock(), DecisionCodec.Decode);
        var run = Play(new DailyWatch(Day), followRecommendedRoute: true);
        byte[][] malformed =
        [
            "{"u8.ToArray(),
            "[null]"u8.ToArray(),
            """[{"action":"awarded","gold":500}]"""u8.ToArray(),
            DecisionCodec.Encode(run.History.SkipLast(1).ToArray()),
            DecisionCodec.Encode([.. run.History, new Decision.Rest()])
        ];
        foreach (var payload in malformed.Append(DecisionCodec.Encode(run.History)))
        {
            var submission = new Submission("Ива", Guid.NewGuid(), Day, payload);
            await service.SubmitAsync(submission, Token);
            Assert.Equal(malformed.Contains(payload) ? VerificationStep.Rejected : VerificationStep.Verified,
                await service.ProcessNextAsync(Token));
            var receipt = await db.LookupAsync("Ива", submission.Attempt, Token);
            Assert.Equal(malformed.Contains(payload) ? ReceiptState.Rejected : ReceiptState.Verified, receipt!.State);
        }
        Assert.Single((await db.LeadersAsync(Day, 10, Token)).Leaders);
    }
}

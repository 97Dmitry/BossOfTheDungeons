using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class DailyTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly DailyWatch Daily = new(new DateOnly(2026, 12, 29));
    private static readonly string Key = new('a', 64);
    private const string Player = "Сокол";

    private static WebApplication Server()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.MapGet(WatchProtocol.Profile, (HttpContext http) =>
            http.Request.Headers.Authorization == $"Bearer {Key}" ? Results.Ok(new Profile(Player)) : Results.Unauthorized());
        app.MapGet(WatchProtocol.Today, (HttpContext http) =>
            http.Request.Headers.ContainsKey("Authorization") ? Results.BadRequest() : Results.Ok(new Assignment(
                Daily.Day, Daily.Seed, Daily.HeroClass.ToString(), [.. Daily.Order.Select(r => r.ToString())],
                DailyWatch.Limit, DailyWatch.BossLife)));
        return app;
    }

    private static async Task WaitFor(GameClient client, string title)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        while (client.Page.Title == "Дозор")
        {
            await Task.Delay(10, timeout.Token);
            client.Poll();
        }
        Assert.Equal(title, client.Page.Title);
    }

    private static void Pick(GameClient client, string name)
    {
        int index = client.Page.Rows.ToList().FindIndex(c => c.Name == name);
        Assert.True(index >= 0, name);
        client.Page.Select(index);
        client.Page.Confirm();
    }

    [Fact]
    public async Task ResumedWatchPostsOnlyOnRequestAndDisplaysTheVerifiedResultAndPublicRanking()
    {
        // Keep real HTTP, authentication headers, SQLite and replay verification in
        // this test. Only the server queue and storage are replaced by local routes.
        await using var app = Server();
        var posted = new TaskCompletionSource<EntryRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.MapPost(WatchProtocol.Entries, (HttpContext http, EntryRequest entry) =>
        {
            if (http.Request.Headers.Authorization != $"Bearer {Key}") return Results.Unauthorized();
            if (entry.Day != Daily.Day || !posted.TrySetResult(entry)) return Results.BadRequest();
            return Results.Accepted(value: new Receipt(entry.Attempt, entry.Day, "Pending", null));
        });
        app.MapGet(WatchProtocol.Entries + "/{attempt:guid}", async (HttpContext http, Guid attempt) =>
        {
            if (http.Request.Headers.Authorization != $"Bearer {Key}") return Results.Unauthorized();
            var entry = await posted.Task.WaitAsync(http.RequestAborted);
            var score = Daily.Evaluate(attempt, DecisionCodec.Decode(entry.Decisions), http.RequestAborted);
            if (attempt != entry.Attempt || score == null) return Results.BadRequest();
            var result = new Score(score.Floors, score.Seals, score.Ticks, score.Points, score.Damage);
            return Results.Ok(new Receipt(attempt, entry.Day, "Verified", result));
        });
        app.MapGet(WatchProtocol.Leaders, async (HttpContext http, DateOnly day) =>
        {
            if (http.Request.Headers.ContainsKey("Authorization") || day != Daily.Day) return Results.BadRequest();
            var entry = await posted.Task.WaitAsync(http.RequestAborted);
            var score = Daily.Evaluate(entry.Attempt, DecisionCodec.Decode(entry.Decisions), http.RequestAborted)!;
            var row = new Standing(Player, score.Points, score.Floors, score.Seals, score.Ticks, score.Damage);
            return Results.Ok(new Leaderboard(day, 1, score.Damage, DailyWatch.BossLife, [row]));
        });
        await app.StartAsync(Token);
        var directory = Directory.CreateTempSubdirectory("botd-daily-");
        try
        {
            var key = Path.Combine(directory.FullName, "key");
            await File.WriteAllTextAsync(key, Key, Token);
            var run = await Play(app.Urls.Single(), key, directory.FullName, posted.Task);
            Assert.True(posted.Task.IsCompletedSuccessfully);
            var request = await posted.Task;
            Assert.Equal(run.AttemptId, request.Attempt);
            Assert.Equal(run.History, DecisionCodec.Decode(request.Decisions));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static async Task<Campaign> Play(string address, string key, string directory, Task<EntryRequest> submitted)
    {
        string path = Path.Combine(directory, "watch.sqlite");
        var launch = Launch.Parse(["--expedition", address, "--key-file", key, "--save", path])!;
        string title = $"Дозор · {Daily.Day:dd.MM.yyyy}";
        using (var first = new GameClient(launch))
        {
            await WaitFor(first, title);
            Assert.False(File.Exists(path));
            Pick(first, "Начать Дозор");
            var game = first.Solo!;
            Assert.Contains(Dungeon.Describe(Daily.Order[0], 1).Name, first.WatchStatus);
            Assert.DoesNotContain(game.Choices, choice => choice.Name == "Повторить поход");
            game.Select((int)Daily.Order[0]);
            game.Confirm();
            first.Poll();
            Assert.Equal(Screen.Battle, game.Screen);
            game.Back();
            first.Poll();
            Assert.Null(first.Solo);
            Pick(first, "Дозор");
            Pick(first, "Ежедневный поход");
            first.Page.Submit(address);
            first.Page.Submit(key);
            await WaitFor(first, title);
            Pick(first, "Продолжить");
            Assert.Equal(game.Run!.AttemptId, first.Solo!.Run!.AttemptId);
            first.Solo.Back();
            first.Poll();
        }
        var saved = new SaveStore(path).Read()!;
        Assert.True(Daily.Matches(saved));
        Assert.Equal(Player, saved.Hero.Name);
        Assert.Single(saved.History);
        using var client = new GameClient(launch);
        await WaitFor(client, title);
        Pick(client, "Новая попытка");
        Pick(client, "Отмена");
        Pick(client, "Продолжить");
        var active = client.Solo!;
        var run = active.Run!;
        Assert.Equal(saved.AttemptId, run.AttemptId);
        Assert.Equal(saved.History, run.History);
        Assert.Equal(Screen.Battle, active.Screen);
        while (client.Solo != null)
        {
            Assert.False(DailyWatch.Finished(run));
            if (run.Battle is { } battle)
            {
                var move = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical);
                if (move.TargetsEnemy()) active.Aim(move.Target);
                int index = active.Choices.ToList().FindIndex(c => c.Order == new Decision.Act(move));
                Assert.True(index >= 0);
                active.Select(index);
            }
            else if (active.Screen == Screen.Camp)
                active.Select(run.Depth == DailyWatch.Target ? 0 : (int)Daily.Order[run.Cleared]);
            int count = run.History.Count;
            bool loot = active.Screen == Screen.Loot;
            active.Confirm();
            Assert.Equal(count + (loot ? 0 : 1), run.History.Count);
            client.Poll();
        }
        Assert.Equal("Итог Дозора", client.Page.Title);
        Assert.Null(client.WatchStatus);
        Assert.True(DailyWatch.Finished(run));
        Assert.False(submitted.IsCompleted);
        var score = Daily.Score(run);
        Assert.Contains($"Очки {score.Points}", client.Page.Rows[0].Detail);
        Pick(client, "Отправить решения");
        await WaitFor(client, "Итог проверки");
        Assert.Contains($"Проверено · Очки {score.Points} · Урон {score.Damage}", client.Page.Rows[0].Detail);
        Pick(client, "Рейтинг");
        await WaitFor(client, title);
        Assert.Equal($"1. {Player} · {score.Points}", client.Page.Rows[0].Name);
        Assert.Contains($"Вклад {score.Damage}", client.Page.Rows[0].Detail);
        Pick(client, "В меню");
        Assert.Equal(run.History, new SaveStore(path).Read()!.History);
        return run;
    }

    [Theory]
    [InlineData(true, "отклонил ключ")]
    [InlineData(false, "не подходит")]
    public async Task InvalidKeyOrUnrelatedSaveCannotReplaceTheLocalJournal(bool wrongKey, string reason)
    {
        await using var app = Server();
        await app.StartAsync(Token);
        var directory = Directory.CreateTempSubdirectory("botd-watch-key-");
        try
        {
            var key = Path.Combine(directory.FullName, "key");
            await File.WriteAllTextAsync(key, wrongKey ? new string('b', 64) : Key, Token);
            var path = Path.Combine(directory.FullName, "unrelated.sqlite");
            new SaveStore(path).Write(Campaign.Start("Ива", CharacterClassEnum.Rogue, 7));
            var original = await File.ReadAllBytesAsync(path, Token);
            using var client = new GameClient(Launch.Parse(
                ["--expedition", app.Urls.Single(), "--key-file", key, "--save", path])!);
            await WaitFor(client, "Дозор недоступен");
            Assert.Contains(reason, Assert.Single(client.Page.Rows).Detail);
            client.Page.Back();
            Assert.Null(client.Solo);
            Assert.Equal(original, await File.ReadAllBytesAsync(path, Token));
        }
        finally { directory.Delete(recursive: true); }
    }
}

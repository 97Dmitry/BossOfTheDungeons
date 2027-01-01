using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class WorkshopTerminalTests
{
    [Fact]
    public void LethalOpeningNamesTheGuardianBeforeTheFirstBlow()
    {
        var hall = Fork().Start with { Enemies = [new(EnemyKind.Widow, 80, 200)] };
        var run = new WorkshopRun(new HallPack("web", "Паутина", new string('b', 64), hall.Id, [hall]), 37);
        Assert.True(run.Finished);
        var reel = BattleReel.Solo(run.Hero.Class, run.Battle, null)!;
        Assert.Equal(BattleReel.Action.Arrival, reel[0].Kind);
        var page = new Page("Итог", [new("Назад")], _ => []) { Reel = reel, PlayImpact = true };
        string frame = Layout.Render(page, 0, 0, 120, 36, false, phase: 3).Text;
        Assert.Contains("Вдова моста", frame);
        Assert.DoesNotContain("Защита", frame);
    }

    [Fact]
    public void CustomTollkeeperUsesTheAuthorsBackdropAtTheEndOfTheFight()
    {
        var hall = Fork().Start with { Enemies = [new(EnemyKind.Tollkeeper, 1, 1)] };
        var run = new WorkshopRun(new HallPack("gate", "Порог", new string('a', 64), hall.Id, [hall]), 37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        var action = run.LastAction!;
        string Finale(Route route)
        {
            var before = action.Before with { Room = action.Before.Room with { Route = route } };
            var reel = BattleReel.Solo(run.Hero.Class, run.Battle, action with { Before = before });
            var page = new Page("Итог", [new("Назад")], _ => []) { Reel = reel, PlayImpact = true };
            return Layout.Render(page, 0, 0, 120, 36, true, phase: 4).Text;
        }
        Assert.NotEqual(Finale(Route.Secret), Finale(Route.Shelter));
    }

    private static HallPack Fork(string name = "Развилка")
    {
        Passage[] exits = [
            new("safe", "К фонарю", "Выйти у реки.", "L", null, new(7, 0, 0, 0, []),
                new("Плата за лодку", "Монеты лежат под веслом.", "$")),
            new("mine", "В шахту", "Пройти под мостом.", "M", null, new(23, 0, 0, 0, []),
                new("Жалованье", "Старшина выдал деньги за смену.", "#"))
        ];
        Hall hall = new("fork", name, "Над рекой два огня.", "F", 1, [Hazard.Drought],
            [new(EnemyKind.Guard, 1, 1)], [.. exits], new("На переправе", "Страж проверяет лодки.", "!"));
        return new("gates", "У врат", new string('a', 64), hall.Id, [hall]);
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void MapShowsOpponentsConditionsAndBothDoorsWithoutStarting(int width, int height, bool ascii)
    {
        var session = new WorkshopSession(() => Fork(), 37);
        var terminal = new ScriptedTerminal("2", "]", "]", "]", "]", "]", "0", "q")
        {
            Width = width,
            Height = height,
            Ascii = ascii
        };
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Null(session.Run);
        string text = string.Join('\n', terminal.Frames);
        foreach (string part in new[] { "Сид 37", "Развилка", "Ржавый страж", "Засуха", "К фонарю", "В шахту" })
            Assert.Contains(part, text);
        Assert.DoesNotContain('\u001b', text);
        Assert.All(terminal.Frames, frame =>
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width)));
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void TheMapNamesTheEncounterAndEachDoorShowsItsOwnPrizeBeforePayment(int width, int height, bool ascii)
    {
        var session = new WorkshopSession(() => Fork(), 37);
        var terminal = new ScriptedTerminal("1", "1", "s", "enter", "q")
        {
            Width = width,
            Height = height,
            Ascii = ascii
        };
        WorkshopScreen.Open(session, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("[!] На переправе", terminal.Frames[0]);
        Assert.Contains("Страж проверяет лодки.", terminal.Frames[0]);
        Assert.Contains("Ржавый страж", terminal.Frames[0]);
        Assert.Contains("[$] Плата за лодку", terminal.Frames[2]);
        Assert.Contains("Монеты лежат под веслом.", terminal.Frames[2]);
        Assert.Contains("+7 золота", terminal.Frames[2]);
        Assert.DoesNotContain("Жалованье", terminal.Frames[2]);
        foreach (var frame in terminal.Frames.Skip(3))
        {
            Assert.Contains("[#] Жалованье", frame);
            Assert.Contains("Старшина выдал деньги за смену.", frame);
            Assert.Contains("+23 золота", frame);
            Assert.DoesNotContain("Плата за лодку", frame);
        }
        Assert.Equal(23, session.Run!.LastReward!.Gold);
        Assert.All(terminal.Frames, frame =>
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width)));
    }

    [Theory]
    [InlineData("1", 7)]
    [InlineData("2", 23)]
    public void OneStrikeThenAnExplicitExitSelectsItsOwnReward(string exit, int gold)
    {
        var session = new WorkshopSession(() => Fork(), 37);
        var terminal = new ScriptedTerminal("1", "1", exit, "q");
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Развилка", terminal.Frames[1]);
        Assert.Contains("К фонарю", terminal.Frames[2]);
        Assert.Contains("В шахту", terminal.Frames[2]);
        Assert.Contains("Маршрут пройден", terminal.Frames[3]);
        Assert.True(session.Run!.Finished);
        Assert.Equal(gold, session.Run.LastReward!.Gold);
    }

    [Fact]
    public void RestartClearsTheHeroAndKeepsTheCompletedRouteForExport()
    {
        var session = new WorkshopSession(() => Fork(), 37);
        var terminal = new ScriptedTerminal("1", "1", "2", "1", "q");
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Empty(session.Run!.Journal.Steps);
        Assert.Null(session.Run.LastReward);
        Assert.Equal("mine", session.Recording!.Steps[^1].ExitId);
        Assert.Equal(23, session.Recording.Restore(session.Pack).LastReward!.Gold);
    }

    [Fact]
    public void FollowingADoorOnTheMapDoesNotGrantItOrMoveTheStartingPoint()
    {
        var first = Fork().Start;
        var next = first with { Id = "well", Name = "Колодец" };
        var gate = first with { Exits = [first.Exits[0] with { Target = next.Id }] };
        var pack = new HallPack("gates", "У врат", new string('a', 64), gate.Id, [next, gate]);
        var session = new WorkshopSession(() => pack, 37);
        var terminal = new ScriptedTerminal("2", "enter", "enter", "enter", "0", "0", "1", "q");
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Выходы · Развилка", terminal.Frames[2]);
        Assert.Contains("Выходы · Колодец", terminal.Frames[4]);
        Assert.Same(gate, session.Run!.Current);
        Assert.Empty(session.Run.Journal.Steps);
    }

    [Fact]
    public void EscapeDiscardsTheTrialBeforeReloadAndAnInvalidEditKeepsTheLastGoodPack()
    {
        int reads = 0;
        var session = new WorkshopSession(() => ++reads switch
        {
            1 => Fork(),
            2 => throw new InvalidDataException("Потерян переход"),
            _ => Fork("Колодец")
        }, 37);
        var terminal = new ScriptedTerminal("1", "0", "3", "enter", "3", "1", "q");
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(3, reads);
        Assert.Contains("Потерян переход", terminal.Frames[3]);
        Assert.Contains("Развилка", terminal.Frames[4]);
        Assert.Contains("Колодец", terminal.Frames[^1]);
        Assert.Equal("Колодец", session.Run!.Current.Name);
    }
}

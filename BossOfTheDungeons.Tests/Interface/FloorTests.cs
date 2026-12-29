using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Battles;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class FloorTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(76, 18)]
    [InlineData(120, 36)]
    public void ComparingHallsKeepsOneDestinationAndDoesNotAdvanceTheCampaign(int width, int height)
    {
        var run = EchoCheckpoint.BeforeTactical(3);
        var history = run.History.ToArray();
        var terminal = new ScriptedTerminal("d", "d", "1", "0", "q") { Width = width, Height = height };
        int checkpoints = 0;
        new CampScreen(new Session(run, new Menu(terminal), () => checkpoints++)).Open();

        string[] halls = ["Тихий ход — лечение", "Сокровищница — добыча", "Алтарь охоты — элита"];
        for (int i = 0; i < halls.Length; i++)
        {
            string camp = terminal.Frames[i];
            Assert.Contains("Пройдено: 2 из 16", camp);
            Assert.Contains("Хранитель на этаже 4", camp);
            Assert.Contains("Следующий бой", camp);
            Assert.Contains(halls[i], camp);
            Assert.Contains(halls[i], terminal.Frames[3]);
            Assert.Contains($"Угроз: {i}", terminal.Frames[3]);
        }
        Assert.All(terminal.Frames, frame =>
        {
            Assert.Contains("Этаж 3/16", frame);
            Assert.Contains("Победа в любом зале откроет этаж 4.", frame);
        });
        Assert.Contains("Выберите один зал", terminal.Frames[3]);
        Assert.Equal(terminal.Frames[2], terminal.Frames[4]);
        Assert.Equal(history, run.History);
        Assert.Equal(0, checkpoints);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(1, "2221", "Один предмет", 15, 49, 0, 40)]
    [InlineData(2, "22", "Два предмета", 22, 61, 0, 15)]
    [InlineData(3, "22521", "Редкая вещь или реликвия", 15, 73, 3, 15)]
    public void OneVictoryInAnyHallGrantsThePreviewedRewardAndOpensFloorTwo(
        int hall, string moves, string drops, int gold, int xp, int shards, int heal)
    {
        var terminal = new ScriptedTerminal(["1", "3", "Тарра", "1", .. Enumerable.Repeat("d", hall - 1), "",
            .. moves.Select(key => key.ToString()), "1", "q"])
        { Width = 42, Height = 16 };
        Assert.Equal(0, new Game(new Menu(terminal), null, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        int battle = 4 + hall;
        string preview = terminal.Frames[battle - 1];
        Assert.Contains(drops, preview);
        Assert.Contains($"{gold} золота · {xp} опыта", preview);
        Assert.Contains($"Лечение {heal}%", preview);
        if (shards > 0) Assert.Contains($"{shards} осколка", preview);
        Assert.Contains("Этаж 1/16 · Такт 2/30", terminal.Frames[battle]);
        string victory = terminal.Frames[^2];
        Assert.Contains("Победа · Этаж 1 пройден", victory);
        Assert.Contains("Открыт этаж 2.", victory);
        Assert.Contains($"+{xp} опыта   +{gold} золота   +{shards} оск.", victory);
        Assert.Contains($"Лечение {heal}%", victory);
        Assert.Contains("Пройдено: 1 из 16", terminal.Frames[^1]);
        Assert.Contains("Этаж 2/16", terminal.Frames[^1]);
    }

    [Theory]
    [InlineData(76, 16)]
    [InlineData(76, 22)]
    [InlineData(120, 36)]
    public void WideScoutingAlignsTheThreeRewardsForComparison(int width, int height)
    {
        var run = EchoCheckpoint.BeforeTactical(1);
        var terminal = new ScriptedTerminal("1", "q") { Width = width, Height = height };
        new CampScreen(new Session(run, new Menu(terminal), () => { })).Open();
        string[] rows = terminal.Frames[^1].Split('\n');
        Assert.Contains(rows, row => row.Contains("Один предмет") && row.Contains("Два предмета")
            && row.Contains("Редкая вещь или реликвия"));
        Assert.Contains(rows, row => row.Contains("15 золота · 49 опыта") && row.Contains("22 золота · 61 опыта")
            && row.Contains("15 золота · 73 опыта"));
        Assert.Contains(rows, row => row.Contains("Лечение 40%") && row.Contains("Лечение 15% · 3 осколка"));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(76, 22)]
    [InlineData(120, 36)]
    public void EchoWarnsAboutARepeatedHallBeforeEnteringOrScrolling(int width, int height)
    {
        var run = EchoCheckpoint.BeforeTactical(17);
        int start = run.History.Count;
        Assert.True(run.Play(new Decision.Sign(ContractKind.Pilgrimage, Slot.Belt)));
        foreach (var decision in EchoCheckpoint.ThroughTactical(18).Skip(start)) Assert.True(run.Play(decision));

        var terminal = new ScriptedTerminal("1", "d", "q") { Width = width, Height = height };
        new CampScreen(new Session(run, new Menu(terminal), () => { })).Open();
        const string warning = "Повтор зала сорвёт контракт!";
        Assert.Contains("Пройдено: 17 из 24", terminal.Frames[0]);
        Assert.Contains(warning, terminal.Frames[0]);
        Assert.Contains(warning, terminal.Frames[1]);
        Assert.DoesNotContain(warning, terminal.Frames[2]);
        Assert.All(terminal.Frames, frame =>
        {
            Assert.Contains("Этаж 18/24", frame);
            Assert.Contains("Победа в любом зале откроет этаж 19.", frame);
            string controls = frame.Split('\n')[^1];
            Assert.Contains("←→ зал", controls);
            Assert.Contains("C контракт", controls);
        });
        Assert.False(run.Contract!.Broken);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(80)]
    [InlineData(120)]
    public void EchoShowsTheFloorAndContractAlongsideALargeTurnResult(int width)
    {
        var run = EchoCheckpoint.BeforeTactical();
        Assert.True(run.Play(new Decision.Sign(ContractKind.Haste, Slot.Belt)));
        var enemy = Arena.Foe(life: 3000, strength: 150);
        var initial = Battle.Begin(run.Hero, new Dungeon(17, Route.Shelter, [], [enemy]), run.Contract);
        var before = Combat.Open(run.Hero, initial, run.Seed);
        before.Enemies[0].Effects.Apply(Status.Poison, 1200, 2);
        before.Barrier = 100;
        var command = Command.Attack(SkillId.Basic);
        var result = new Combat(run.Hero, before, run.Seed).Commit(command)!;
        Assert.True(before.Life > result.Next.Life);
        Assert.True(result.DamageTo(0) >= 1000);
        Assert.False(result.Next.Over);
        var previous = new PlayedTurn(before, command, result);
        var page = new BattleView(run.Hero, result.Next, run.Seed, 0, previous).Build();
        string[] rows = Layout.Render(page, 0, 0, width, 16, false).Text.Split('\n');

        Assert.Contains("Этаж 17/24", rows[0]);
        Assert.Contains($"Такт {result.Next.Round}", rows[0]);
        Assert.Contains($"До звона {TacticalInfo.Time(result.Next.Time)}/10 т.", rows[0]);
        string outcome = Assert.Single(rows, line => line.Contains("Итог:"));
        Assert.Contains($"врагам −{enemy.Health - result.Next.Enemies[0].Health}", outcome);
        Assert.Contains($"−{before.Life - result.Next.Life}", outcome);
        Assert.Contains("−100", outcome);
    }

    [Theory]
    [InlineData(4, "Победа откроет этаж 5.")]
    [InlineData(8, "Победа откроет этаж 9.")]
    [InlineData(12, "Победа откроет этаж 13.")]
    [InlineData(16, "Победа завершит кампанию.")]
    [InlineData(20, "Победа откроет этаж 21.")]
    [InlineData(24, "Победа завершит Эхо.")]
    public void AGuardianHasOneMandatoryFightWithAnExplicitOutcome(int floor, string outcome)
    {
        var run = EchoCheckpoint.BeforeTactical(floor);
        bool echo = floor > 16;
        var terminal = new ScriptedTerminal("d", "1", "1") { Width = 42, Height = 16 };
        var camp = new CampScreen(new Session(run, new Menu(terminal), () => { }));
        Assert.True(camp.Open());
        Assert.Equal(terminal.Frames[0], terminal.Frames[1]);
        Assert.Contains(echo ? $"Два хранителя на этаже {floor}" : $"Хранитель на этаже {floor}", terminal.Frames[0]);
        Assert.Contains("ОБЯЗАТЕЛЬНЫЙ БОЙ", terminal.Frames[0]);
        Assert.Contains("Обязательный бой", terminal.Frames[2]);
        Assert.All(terminal.Frames, frame =>
        {
            Assert.Contains($"Этаж {floor}/{(echo ? 24 : 16)}", frame);
            Assert.Contains(outcome, frame);
            Assert.DoesNotContain("←→ зал", frame);
            Assert.DoesNotContain("Тихий ход", frame);
        });
        Assert.Equal(Route.Boss, run.Battle!.Room.Route);
        Assert.Equal(floor - 1, run.Cleared);
    }

    [Theory]
    [InlineData(42, 24)]
    [InlineData(75, 24)]
    [InlineData(76, 18)]
    [InlineData(120, 36)]
    public void TheMapMarksBothTheFloorAndItsGuardianEvenWithoutColor(int width, int height)
    {
        var run = EchoCheckpoint.BeforeTactical(12);
        var page = new CampScreen(new Session(run, new Menu(new ScriptedTerminal()), () => { })).Build();
        string map = Layout.Render(page, 0, 0, width, height, false).Text;
        Assert.Contains("✓ пройдено", map);
        Assert.Contains("◈ впереди", map);
        Assert.Contains("◆ хранитель", map);
        Assert.Contains("✓4◆", map);
        Assert.Contains("✓8◆", map);
        Assert.Contains("✓11", map);
        Assert.Contains("◈12◆", map);
        Assert.Contains("16◆", map);
        Assert.DoesNotContain("17◆", map);

        string ascii = Layout.Render(page, 0, 0, width, height, false, ascii: true).Text;
        Assert.Contains("+8*", ascii);
        Assert.Contains("@12*", ascii);
        Assert.Contains("16*", ascii);
    }
}

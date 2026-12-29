using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Battles;
using static BossOfTheDungeons.Dungeons.District;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class TrialBattleLogTests
{
    private readonly Character _hero = Character.Create("Дозор", CharacterClassEnum.Warrior);

    [Theory]
    [InlineData(Foundry, Move.Cast, 1, 3, "Добавка Литейщика · барьер −25")]
    [InlineData(Gardens, Move.Bloom, 0, 3, null)]
    [InlineData(Gardens, Move.Bloom, 1, 3, "Добавка Садовницы · фляга −1 заряд")]
    [InlineData(Observatory, Move.Eclipse, 1, 2, "Добавка Звездочёта · сила ×1,25")]
    [InlineData(Observatory, Move.Eclipse, 1, 3, null)]
    [InlineData(Heart, Move.Oblivion, 1, 3, "Добавка Литейщика · барьер −25")]
    public void OnlyTheRecordedResponseNamesTheAppliedEffect(District district, Move move, int flasks,
        int manaAfterAttack, string? addition)
    {
        var room = district == Heart ? TrialBossTests.Room(Heart, Gardens, Observatory, Foundry) : TrialBossTests.Room(district);
        var state = Battle.Begin(_hero, room);
        var enemy = state.Enemies[0];
        enemy.Readiness = Initiative.Threshold - 500 * Initiative.Rate(enemy.Initiative);
        state.HeroReadiness = Initiative.Threshold;
        state.Flasks = flasks;
        state.Mana = manaAfterAttack + SkillPlan.Build(_hero, _hero.Stats(), SkillId.SteelStrike).Cost;
        if (district is Foundry or Heart) state.Barrier = 51;
        state.Wounds.Apply(Status.Poison, 1, 2);
        state.Wounds.Apply(Status.Shock, 0, 2);
        state.Wounds.Apply(Status.Burn, 1, 2);

        var command = Command.Attack(SkillId.SteelStrike);
        var view = new BattleView(_hero, state, 37, 0);
        var preview = view.Combat.Preview(command)!;
        Assert.Equal(manaAfterAttack, preview.Next.Mana);
        Assert.DoesNotContain(view.Build().Details(view.IndexOfAction(command)),
            line => line.Text.Contains("Добавка") || line.Text.Contains(Intent.NameOf(move)));

        var turn = view.Combat.Commit(command)!;
        Assert.Equal(preview.Events, turn.Events.Take(preview.Events.Count));
        Assert.Contains(turn.Events, e => e.ExecutedMove == move);
        var previous = new PlayedTurn(state, command, turn);
        var after = new BattleView(_hero, turn.Next, 37, 0, previous);
        var lastAction = after.Build().Details(after.Commands.Length + 1);
        var replay = new Panel();
        BattleLog.Append(replay, turn.Next, turn.Events.Skip(preview.Events.Count));
        Assert.Contains(replay, l => l.Text.Contains(Intent.NameOf(move)));
        string[] expected = addition == null ? [] : [addition];
        foreach (var panel in new[] { lastAction, replay })
            Assert.Equal(expected, panel.Select(l => l.Text).Where(text => text.StartsWith("Добавка")));
        Assert.Equal(turn.Events, view.Combat.Commit(command)!.Events);
    }

    [Fact]
    public void ScoutingAndInspectionExplainTheCycleWithoutPredictingTheNextMove()
    {
        var room = TrialBossTests.Room(Heart, Gardens, Observatory, Foundry);
        var battle = Battle.Begin(_hero, room);
        var scout = new Panel();
        CampScreen.AppendThreats(scout, _hero, room);
        var first = BattleLog.Inspect(battle, 0, _hero.Stats());
        battle.Enemies[0].Oblivions++;
        var next = BattleLog.Inspect(battle, 0, _hero.Stats());
        Assert.Equal(first.ToArray(), next.ToArray());
        foreach (var panel in new[] { scout, first })
        {
            Assert.Contains(panel, l => l.Text.Contains("в обратном порядке побед"));
            Assert.Contains(panel, l => l.Text.Contains("половину барьера"));
            Assert.Contains(panel, l => l.Text.Contains("один заряд фляги"));
            Assert.Contains(panel, l => l.Text.Contains("меньше 3 маны"));
            Assert.DoesNotContain(panel, l => l.Text.Contains("Сейчас и далее") || l.Text.Contains("До Забвения"));
        }
    }

    [Fact]
    public void ScoutingOnlyAdvertisesUniqueItemsForTheNamesake()
    {
        foreach (var district in Enum.GetValues<District>())
        {
            var panel = new Panel();
            CampScreen.AppendThreats(panel, _hero, TrialBossTests.Room(district));
            Assert.Equal(district == Heart, panel.Any(line => line.Text.StartsWith("Добыча ·")));
            Assert.Equal(district == Heart, panel.Any(line => line.Text.Contains("Бросок уже учтён")));
        }
    }

    [Fact]
    public void NarrowReviewAfterAFlaskStillShowsTheFinalTrialClock()
    {
        var room = TrialBossTests.Room(Heart, Foundry, Gardens, Observatory);
        var battle = Battle.Begin(_hero, room) with { Round = 29, Drank = true };
        var page = new BattleView(_hero, battle, 37, 0, review: true).Build();
        Assert.NotNull(page.CompactTitle);
        Assert.Contains("Испытание 4/4", page.CompactTitle);
        Assert.EndsWith("29/30", page.CompactTitle);
        Assert.True(page.CompactTitle.Length <= 42 - 1 - 4);
    }
}

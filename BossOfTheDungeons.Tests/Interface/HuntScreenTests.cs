using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class HuntScreenTests
{
    [Fact]
    public void EachPathShowsItsThreeSourcesOnlyInNewCampaigns()
    {
        foreach (var path in Enum.GetValues<Ascendancy>().Where(p => p != Ascendancy.None))
        {
            string Report(EncounterRules rules)
            {
                var panel = new Panel();
                TalentScreen.AppendPathItem(panel, rules, path);
                return string.Join('\n', panel.Select(line => line.Text));
            }
            var item = Uniques.For(path);
            var report = Report(EncounterRules.Hunts);
            Assert.Contains(item.Name, report);
            Assert.Contains(item.Effect, report);
            var sources = MonsterLoot.SourcesFor(path).ToArray();
            Assert.Equal(3, sources.Distinct().Count());
            foreach (var kind in sources)
            {
                var room = new Dungeon(12, Route.Treasury, [], []) { Encounters = EncounterRules.Hunts };
                Assert.Contains(path, MonsterLoot.For(room, Battles.Arena.Foe(kind))!.Value.Paths);
                Assert.Contains(Bestiary.Get(kind).Name, report);
            }
            var classic = Report(EncounterRules.Classic);
            Assert.DoesNotContain(item.Name, classic);
            Assert.Contains("только в новых походах", classic);
        }
    }

    [Theory]
    [InlineData(5, EnemyKind.Oracle, Trait.None, "0,6%", "1,8%")]
    [InlineData(9, EnemyKind.Oracle, Trait.Plated, "1,2%", "3,6%")]
    [InlineData(4, EnemyKind.Keeper, Trait.None, "4%", "24%")]
    [InlineData(24, EnemyKind.Ringer, Trait.None, "6%", "36%")]
    public void ScoutListsOnlyPossibleDropsAndTheirConditions(int depth, EnemyKind kind, Trait trait,
        string each, string total)
    {
        var run = Campaign.Start("Иней", CharacterClassEnum.Ranger, 37);
        var enemy = Battles.Arena.Foe(kind, trait: trait);
        var room = new Dungeon(depth, enemy.Boss ? Route.Boss : Route.Treasury, [], [enemy])
        { Encounters = run.Encounters };
        string Report(Dungeon current)
        {
            var panel = new Panel();
            CampScreen.AppendThreats(panel, run.Hero, current);
            return string.Join('\n', panel.Select(line => line.Text));
        }
        var scout = Report(room);
        Assert.Contains($"по {each}", scout);
        Assert.Contains($"всего {total}", scout);
        Assert.Contains($"Добыча · {enemy.Name}", scout);
        var paths = MonsterLoot.For(room, enemy)!.Value.Paths;
        foreach (var path in Enum.GetValues<Ascendancy>().Where(p => p != Ascendancy.None))
        {
            var item = Uniques.For(path);
            Assert.Equal(paths.Contains(path), scout.Contains(item.Name));
            if (paths.Contains(path)) Assert.Contains(item.Effect, scout);
        }
        Assert.DoesNotContain("Добыча ·", Report(room with { Encounters = EncounterRules.Classic }));
        Assert.DoesNotContain("Добыча ·", Report(room with { Depth = 3 }));
        Assert.Equal(scout, Report(room));
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ScoutAndReviewKeepTheHunterAndTheAnswerVisible(int width, int height)
    {
        var run = Campaign.Start("Иней", CharacterClassEnum.Mage, 37);
        var art = new HashSet<Sprite>();
        foreach (int depth in new[] { 5, 9, 13 })
        {
            var room = Dungeon.Generate(new(run.Seed), depth, Route.Altar, run.Encounters);
            var hunter = room.Enemies[0];
            var aura = Bestiary.Aura(hunter.Catalyst);
            var prize = room.Hunt!.Prize;
            Assert.True(art.Add(Sprites.Monster(hunter.Kind)));
            var report = new Panel();
            CampScreen.AppendThreats(report, run.Hero, room);
            string scout = string.Join('\n', report.Select(line => line.Text));
            Assert.Contains(prize.Name, scout);
            Assert.Contains(prize.Effect, scout);
            Assert.Contains(hunter.Type.Warning!, scout);
            Assert.Contains(aura.Effect, scout);
            var battle = Battle.Begin(run.Hero, room);
            foreach (bool review in new[] { false, true })
            {
                var view = new BattleView(run.Hero, battle, run.Seed, 0, review: review);
                var page = view.Build();
                string details = string.Join('\n', page.Details(view.Commands.Length).Select(line => line.Text));
                Assert.Contains(hunter.Name, details);
                Assert.Contains(aura.Name, details);
                Assert.Contains(hunter.Type.Warning!, details);
                Assert.All(hunter.Pattern, move => Assert.Contains(Intent.NameOf(move), details));
                var frame = Layout.Render(page, 1, 0, width, height, false);
                Assert.Contains("◆", frame.Text);
                Assert.Contains(hunter.Name.Split(',')[0], frame.Text);
                Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
                Assert.Equal(frame, Layout.Render(page, 1, 0, width, height, false));
                Assert.Equal(1, battle.Round);
            }
        }
        Assert.Empty(run.History);
    }
}

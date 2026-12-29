using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class HuntScreenTests
{
    [Fact]
    public void WarriorCanScoutAndWinTheFirstHunt()
    {
        const string start = "1 1 Борис 3 1 1 0 4 e 1 1 3 2 1 1";
        const string second = "3 d 1 1 0 1 1 3 2 2 1";
        const string third = "3 d 1 2 0 4 w e 0 1 1 3 2 2 1";
        const string keeper = "1 1 2 x 2 2 4 5 f 2 2 2 1 1";
        const string hunt = "1 d d ] ] ] ] ] ] ] ] ] ] ] ] ] ] enter 4 2 d f 3 5 a 3 q";
        var keys = $"{start} {second} {third} {keeper} {hunt}".Split(' ');
        var terminal = new ScriptedTerminal(keys) { Width = 120, Height = 36 };
        Assert.Equal(0, new Game(new Menu(terminal), null, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        var frames = terminal.Frames;
        Assert.Contains(frames, f => f.Contains("Итог: Срыв + Стальной удар"));
        Assert.Contains(frames, f => f.Contains("Веретено охоты") && f.Contains("152/152")
            && f.Contains("Шанс на страницу 12%") && f.Contains("Ловчая сеть / Три иглы"));
        string drops = frames.Last(f => f.Contains("Выберите один зал"));
        Assert.Contains("Добыча · Кровяная гадюка", drops);
        Assert.Contains("по 0,6%, всего 2,4%", drops);
        Assert.Contains("Парные клыки", drops);
        Assert.Contains("на ход меньше.", drops);
        Assert.Contains("Открыт этаж 6", frames[^1]);
        Assert.Contains("Веретено охоты", frames[^1]);
        Assert.Contains("128/168", frames[^1]);
    }

    [Fact]
    public void EachPathShowsItsThreeSources()
    {
        foreach (var path in Enum.GetValues<Ascendancy>().Where(p => p != Ascendancy.None))
        {
            var panel = new Panel();
            TalentScreen.AppendPathItem(panel, path);
            var item = Uniques.For(path);
            var report = string.Join('\n', panel.Select(line => line.Text));
            Assert.Contains(item.Name, report);
            Assert.Contains(item.Effect, report);
            var sources = MonsterLoot.SourcesFor(path).ToArray();
            Assert.Equal(3, sources.Distinct().Count());
            foreach (var kind in sources)
            {
                var room = new Dungeon(12, Route.Treasury, [], []);
                Assert.Contains(Uniques.For(path), MonsterLoot.For(room, Battles.Arena.Foe(kind))!.Value.Items);
                Assert.Contains(Bestiary.Get(kind).Name, report);
            }
        }
    }

    [Theory]
    [InlineData(5, EnemyKind.Oracle, Trait.None, "0,6%", "1,8%")]
    [InlineData(5, EnemyKind.Viper, Trait.None, "0,6%", "2,4%")]
    [InlineData(9, EnemyKind.Chimera, Trait.Plated, "1,2%", "4,8%")]
    [InlineData(9, EnemyKind.Oracle, Trait.Plated, "1,2%", "3,6%")]
    [InlineData(4, EnemyKind.Keeper, Trait.None, "4%", "24%")]
    [InlineData(24, EnemyKind.Ringer, Trait.None, "6%", "36%")]
    public void ScoutListsOnlyPossibleDropsAndTheirConditions(int depth, EnemyKind kind, Trait trait,
        string each, string total)
    {
        var run = Campaign.Start("Иней", CharacterClassEnum.Ranger, 37);
        var enemy = Battles.Arena.Foe(kind, trait: trait);
        var room = new Dungeon(depth, enemy.Boss ? Route.Boss : Route.Treasury, [], [enemy]);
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
        var items = MonsterLoot.For(room, enemy)!.Value.Items;
        foreach (var id in Enum.GetValues<UniqueId>().Where(id => id != UniqueId.None))
        {
            var item = Uniques.Get(id);
            Assert.Equal(items.Contains(item), scout.Contains(item.Name));
            if (items.Contains(item)) Assert.Contains(item.Effect, scout);
        }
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
        var art = new HashSet<Sprite>();
        foreach (int depth in new[] { 5, 9, 13 })
        {
            var run = EchoCheckpoint.BeforeTactical(depth);
            var history = run.History.ToArray();
            var room = run.Scout(Route.Altar);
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
            Assert.DoesNotContain("По кругу:", scout);
            var battle = Combat.Open(run.Hero, Battle.Begin(run.Hero, room), run.Seed);
            Assert.False(battle.Over);
            int time = battle.Time;
            var target = battle.Enemies[0];
            foreach (bool review in new[] { false, true })
            {
                var view = new BattleView(run.Hero, battle, run.Seed, 0, review: review);
                var page = view.Build();
                string details = string.Join('\n', page.Details(view.Commands.Length).Select(line => line.Text));
                Assert.Contains(hunter.Name, details);
                Assert.Contains(aura.Name, details);
                Assert.Contains(hunter.Type.Warning!, details);
                Assert.Contains($"Инициатива {TacticalInfo.Speed(target.Initiative)}", details);
                Assert.Contains($"Готовность {target.Readiness}/{Initiative.Threshold}", details);
                Assert.Contains($"Энергия {target.Energy}/{Enemy.MaxEnergy}", details);
                Assert.DoesNotContain("По кругу:", details);
                Assert.DoesNotContain("Сейчас и далее:", details);
                var frame = Layout.Render(page, 1, 0, width, height, false);
                Assert.Contains("◆", frame.Text);
                Assert.Contains(hunter.Name.Split(',')[0], frame.Text);
                Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
                Assert.Equal(frame, Layout.Render(page, 1, 0, width, height, false));
                Assert.Equal(time, battle.Time);
            }
            Assert.Equal(history, run.History);
        }
    }
}

using System.Text.RegularExpressions;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class BattleArtTests
{
    private static Page Encounter(int depth)
    {
        var mage = Hero(CharacterClassEnum.Mage);
        var room = new Dungeon(depth, Route.Shelter, [], [Foe(EnemyKind.Viper), Foe(EnemyKind.Hound)]);
        var state = Battle.Begin(mage, room) with { HeroReadiness = Initiative.Threshold };
        return new BattleView(mage, state, 37, 0).Build();
    }

    private static string Visible(string text) => Regex.Replace(text, @"\x1B\[[0-9;]*m", "");

    [Theory]
    [InlineData(75, 8)]
    [InlineData(119, 16)]
    public void TheCryptHasMovingWaterBelowTheArchesInsteadOfASpiderOnTheBridge(int width, int height)
    {
        string Scene(Route route, int phase)
        {
            var canvas = new Canvas(width, height + 2, true);
            var room = new Dungeon(6, route, [], [Foe(EnemyKind.Tollkeeper)]);
            BattleBackdrop.Draw(canvas, room, 1, height, width / 2, phase);
            return canvas.Encode(false, false, false);
        }
        string still = Scene(Route.Secret, 0);
        Assert.Contains("≈", still);
        Assert.DoesNotContain("≈", Scene(Route.Shelter, 0));
        Assert.DoesNotContain("╱╲◆╱╲", still);
        Assert.NotEqual(still, Scene(Route.Secret, 1));
        var rows = still.Split('\n');
        Assert.Equal(new string(' ', width), rows[0]);
        Assert.Equal(new string(' ', width), rows[^1]);
    }

    [Theory]
    [InlineData(75, 12)]
    [InlineData(119, 22)]
    public void AtlasDistinguishesTrialsEvenWithoutColor(int width, int height)
    {
        string Draw(bool trial, int phase)
        {
            var canvas = new Canvas(width, height, false);
            BattleBackdrop.Draw(canvas, 24, true, trial, 1, height - 2, width / 2, phase);
            return canvas.Encode(false, false, false);
        }
        Assert.Contains("♛", Draw(true, 0));
        Assert.DoesNotContain("♛", Draw(false, 0));
        Assert.NotEqual(Draw(false, 0), Draw(false, 2));
    }

    [Theory]
    [InlineData(76, 24)]
    [InlineData(80, 24)]
    [InlineData(120, 36)]
    [InlineData(160, 50)]
    public void EveryRegionHasItsOwnSilhouetteAndOnlyTheSceneryMoves(int width, int height)
    {
        var scenes = new HashSet<string>();
        foreach (int depth in new[] { 1, 5, 9, 13, 17, 21 })
        {
            var page = Encounter(depth);
            Assert.True(page.Animated);
            string Frame(int phase, bool rgb) => Layout.Render(page, 1, 0, width, height, true, rgb, phase: phase).Text;
            var still = Frame(0, true);
            var rows = Visible(still).Split('\n');
            Assert.Equal(rows, Visible(Frame(0, false)).Split('\n'));
            Assert.All(rows, line => Assert.Equal(Math.Min(width - 1, 146), line.Length));
            var menu = Array.FindIndex(rows, line => line.Contains("ПРОГНОЗ"));
            Assert.True(menu > 6);
            string scene = string.Join('\n', rows[6..menu]);
            Assert.True(scenes.Add(scene));
            Assert.Contains("╳", scene);
            Assert.NotEqual(still, Frame(1, true));
            foreach (int phase in new[] { 1, 4, 17, 89 })
            {
                var animated = Visible(Frame(phase, true)).Split('\n');
                Assert.Equal(rows[..6], animated[..6]);
                Assert.Equal(rows[(menu - 1)..], animated[(menu - 1)..]);
            }
            Assert.Equal(still, Frame(0, true));
        }
    }

    [Theory]
    [InlineData(42, 16, true, false)]
    [InlineData(75, 24, true, false)]
    [InlineData(76, 16, true, false)]
    [InlineData(80, 24, false, false)]
    [InlineData(120, 36, true, true)]
    [InlineData(120, 36, false, true)]
    public void TextOnlyLayoutsHaveNoMovingScenery(int width, int height, bool color, bool ascii)
    {
        var page = Encounter(1);
        Frame Render(int phase) => Layout.Render(page, 1, 0, width, height, color, ascii: ascii, phase: phase);
        Assert.Equal(Render(0), Render(7));
        string text = Visible(Render(0).Text);
        Assert.Contains("ПРОГНОЗ", text);
        Assert.Contains("Огненный шар", text);
        if (ascii) Assert.Equal(text, new string(text.Select(Canvas.Plain).ToArray()));
    }

    [Theory]
    [InlineData(76, 24)]
    [InlineData(120, 36)]
    public void StageShowsEachAffectedEnemyFromTheSamePreviewAsTheText(int width, int height)
    {
        var mage = Hero(CharacterClassEnum.Mage);
        var battle = Fight(mage, Foe(EnemyKind.Viper, 50), Foe(EnemyKind.Hound, 55));
        var view = new BattleView(mage, battle, 17, 0);
        var page = view.Build();
        foreach (var command in new[] { Command.Attack(SkillId.FireBall), Command.Attack(SkillId.Basic), Command.Guard })
        {
            int choice = view.IndexOfAction(command);
            var expected = Preview(mage, battle, command).Next;
            string[] rows = Visible(Layout.Render(page, choice, 0, width, height, true).Text).Split('\n');
            var line = rows[Array.FindIndex(rows, row => row.Contains("ПРОГНОЗ")) - 1];
            for (int i = 0; i < battle.Enemies.Count; i++)
            {
                int hp = battle.Enemies[i].Health;
                int next = expected.Enemies[i].Health;
                if (hp == next) Assert.DoesNotContain($"{hp} →", line);
                else Assert.Contains($"{hp} → {next}", line);
            }
        }
        Assert.Equal(0, battle.HeroActions);
    }

    [Theory]
    [InlineData(SkillId.FireBall, '✦')]
    [InlineData(SkillId.Storm, 'ϟ')]
    public void AttackEffectBelongsToTheCommittedSpellOnly(SkillId skill, char flash)
    {
        var mage = Hero(CharacterClassEnum.Mage);
        var before = Fight(mage, Foe(EnemyKind.Viper), Foe(EnemyKind.Hound));
        var command = Command.Attack(skill);
        var result = Play(mage, before, command);
        var turn = new PlayedTurn(before, command, result);
        var page = new BattleView(mage, result.Next, 17, 0, turn).Build();
        // Hover the other spell while the previous action is settling.
        int choice = skill == SkillId.FireBall ? 2 : 1;
        string Frame(bool impact, int phase) => Layout.Render(page with { PlayImpact = impact },
            choice, 0, 80, 24, false, phase: phase).Text;
        var still = Frame(false, 0);
        Assert.Equal(still, Frame(false, 2));
        Assert.Equal(still, Frame(true, 12));
        Assert.DoesNotContain(flash, still);
        Assert.Contains(flash, Frame(true, 2));
        var hit = Frame(true, 5);
        for (int i = 0; i < before.Enemies.Count; i++)
            Assert.Contains($"−{before.Enemies[i].Health - result.Next.Enemies[i].Health}", hit);
        Assert.Equal(still.Split('\n').Skip(14), hit.Split('\n').Skip(14));
    }

    [Fact]
    public void EveryEnemyHasItsOwnPortraitThatFitsASingleLane()
    {
        var portraits = new HashSet<string>();
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            var art = Sprites.Monster(kind);
            Assert.InRange(art.Width, 1, 15);
            Assert.InRange(art.Height, 1, 7);
            var screen = new Canvas(15, 7, false);
            art.Paint(screen, 7, 6, Tone.Red, Tone.Gold);
            Assert.True(portraits.Add(screen.Encode(false, false, true)), kind.ToString());
        }
    }
}

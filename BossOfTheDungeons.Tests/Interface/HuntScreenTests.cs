using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class HuntScreenTests
{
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

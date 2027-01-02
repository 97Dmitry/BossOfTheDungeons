using BossOfTheDungeons.Tests.Persistence;
using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class HitReportTests
{
    [Theory]
    [InlineData(42, 16, false)]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, false)]
    [InlineData(120, 36, false)]
    public void TheLastBladeWrapsToTheFirstEnemyEvenWithoutMotion(int width, int height, bool ascii)
    {
        var hero = Veteran(CharacterClassEnum.Shadow);
        Assert.True(hero.ActiveSet.Shape(SkillId.DoubleStrike, Facet.Crosscut));
        var before = Fight(hero, Foe(), Foe(), Foe());
        var command = Command.Attack(SkillId.DoubleStrike, 2);
        var view = new BattleView(hero, before, 17, 2);
        var page = view.Build();
        int selected = view.IndexOfAction(command);
        string frame = Layout.Render(page, selected, 0, width, height, color: false, ascii: ascii).Text;
        Assert.Contains(ascii ? "В3x1>В1x1" : "В3×1→В1×1", frame);
        Assert.Contains(ascii ? "яд x1/1" : "яд ×1/1", frame);
        Assert.All(frame.Split('\n'), row => Assert.True(row.Length < width));

        var played = Play(hero, before, command);
        var log = new Panel();
        BattleLog.Append(log, played);
        const string route = "попаданий 2 → Враг 3 ×1 → Враг 1 ×1";
        Assert.Single(log, line => line.Text.Contains(route));
        Assert.Single(page.Details(selected), line => line.Text.Contains(route));
        Assert.All(before.Enemies, enemy => Assert.Empty(enemy.Effects.Active));
    }

    [Fact]
    public void KillingTheTargetWithTheFirstBlowLeavesNoEchoOrWoundToSpend()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        Assert.True(hero.ActiveSet.Shape(SkillId.SteelStrike, Facet.OpenWound));
        Assert.True(hero.Link(Support.Echo, SkillId.SteelStrike));
        var before = Fight(hero, Foe(life: 1));
        var attack = Command.Attack(SkillId.SteelStrike);
        var forecast = Preview(hero, before, attack);
        var log = new Panel();
        BattleLog.Append(log, forecast);
        Assert.Contains("попаданий 1 → Враг 1 ×1", log[0].Text);
        Assert.Contains("кровь 0 т.", log[0].Text);
        Assert.DoesNotContain(log, l => l.Text.Contains("снято кровотечение"));
    }

    [Fact]
    public void AnEchoSpendsOnlyTheSelectedBurnAndKeepsTheNeighboursBurnInTheForecast()
    {
        var mage = Veteran(CharacterClassEnum.Mage);
        Assert.True(mage.ActiveSet.Shape(SkillId.FireBall, Facet.Detonation));
        Assert.True(mage.Link(Support.Echo, SkillId.FireBall));
        var before = Fight(mage, Foe(life: 3000), Foe(life: 3000));
        var attack = Command.Attack(SkillId.FireBall, 1);
        var view = new BattleView(mage, before, 17, 1);
        var projected = Preview(mage, before, attack);
        var played = Play(mage, before, attack);
        var burst = Assert.Single(played.Events, e => e.Kind == EventKind.Discharge);
        var spent = Assert.Single(burst.Spent);
        Assert.Equal(Status.Burn, spent.Kind);
        var first = Assert.Single(projected.Next.Enemies[0].Effects.Active, w => w.Kind == Status.Burn);
        var summary = view.Build().Details(view.IndexOfAction(attack));
        Assert.Contains(summary, line => line.Text.Contains($"В1 поджог {first.Turns} т. · В2 поджог 0 т."));
        var previous = new PlayedTurn(before, attack, played);
        var after = new BattleView(mage, played.Next, 17, 1, previous).Build();
        var journal = after.Details(after.Options.Count - 1);
        Assert.Single(journal, line => line.Text.Contains($"Взрыв · снят поджог · урон {burst.Amount} · осталось 0 т."));
        Assert.Contains(journal, line => line.Text.Contains($"Сила раны {spent.Power}"));
        string still = Layout.Render(after, 0, 0, 42, 16, color: false).Text;
        Assert.Contains($"→В2×2 · Взрыв −{burst.Amount} · поджог 0 т.", still);
        var reel = Assert.IsType<BattleReel>(after.Reel);
        int hit = played.Events.Where(e => e.Kind == EventKind.Strike && e.Subject == 1).Sum(e => e.Amount);
        Assert.Equal(hit + burst.Amount, reel[0].Damage![1]);
    }

    [Fact]
    public void GuardShowsTheFireballAsAReactionAndDoesNotInventAManualHit()
    {
        var mage = Veteran(CharacterClassEnum.Mage);
        Assert.True(mage.ActiveSet.Shape(SkillId.FireBall, Facet.Firebolt));
        Assert.True(mage.Link(Support.OnGuard, SkillId.FireBall));
        var before = Fight(mage, Foe(), Foe());
        var guard = Command.Guard;
        var view = new BattleView(mage, before, 17, 0);
        var panel = view.Build().Details(view.IndexOfAction(guard));
        var route = Assert.Single(panel, l => l.Text.Contains("попаданий 1 →"));
        Assert.Contains("Огненный шар", route.Text);
        Assert.Contains("Враг 1 ×1", route.Text);
        Assert.DoesNotContain("Враг 2", route.Text);
    }

    [Fact]
    public void WhenPoisonReplacesBurnTheForecastShowsTheDoseAndNoDetonation()
    {
        var mage = Veteran(CharacterClassEnum.Mage);
        foreach (var id in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.FractureIgnition, Talent.BurnToPoison })
            Assert.True(mage.Learn(id));
        Assert.True(mage.ActiveSet.Shape(SkillId.FireBall, Facet.Detonation));
        var before = Fight(mage, Foe(life: 3000));
        var view = new BattleView(mage, before, 17, 0);
        int selected = view.IndexOfAction(Command.Attack(SkillId.FireBall));
        var frame = Layout.Render(view.Build(), selected, 0, 42, 16, color: false).Text;
        Assert.Contains("поджог 0 т. · яд ×1", frame);
        Assert.DoesNotContain("Взрыв −", frame);
    }

    [Fact]
    public void KindlingKeepsTheFireButLeavesNoBleedToOpen()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        Assert.True(hero.Link(Support.Kindling, SkillId.SteelStrike));
        Assert.True(hero.ActiveSet.Shape(SkillId.SteelStrike, Facet.OpenWound));
        var turn = Preview(hero, Fight(hero, Foe()), Command.Attack(SkillId.SteelStrike));
        var log = new Panel();
        BattleLog.Append(log, turn);
        Assert.Contains("В1 кровь 0 т. · В1 поджог 3 т.", log[0].Text);
        Assert.DoesNotContain(log, l => l.Text.Contains("снято кровотечение"));
    }

    [Fact]
    public void TheRecordingShowsTheBurnLeftAfterTheEnemiesMove()
    {
        var recording = BattleRecordingFile.Read(BattleExamples.PathTo("detonation"));
        var terminal = new ScriptedTerminal("q") { Width = 120, Height = 36 };
        ConsoleGame.Watch(recording, new Menu(terminal));

        var frame = Assert.Single(terminal.Frames);
        Assert.Contains("4 → В1×2→В2×2 · поджог 2/0 т.", frame);
        Assert.Contains("Взрыв · снят поджог · урон 22 · осталось 0 т.", frame);
    }

    [Fact]
    public void APracticePreviewSendsTheHitCountWithoutChangingThePublicRoom()
    {
        var source = PartyReplayTests.Fight(2);
        var point = Assert.IsType<PartyPracticePoint>(PartyPracticePoint.At(source, source.History.Count - 1));
        var practice = new LocalPartyPractice(point, false, new PartyBoard());
        var previous = practice.View;
        var reply = practice.Send("hit:doublestrike:0", preview: true);

        Assert.True(reply.Accepted, reply.Message);
        Assert.Contains(reply.Preview!, line => line.Contains("Двойной удар · попаданий 2 → Враг 1 ×2"));
        Assert.Same(previous, practice.View);
        Assert.Equal(0, practice.Practice.Count);
    }

    [Fact]
    public void BothSeatsSeeOneDoseSpentAndTheOtherLeftOnTheVictim()
    {
        var shadow = Veteran(CharacterClassEnum.Shadow);
        Assert.True(shadow.ActiveSet.Shape(SkillId.DoubleStrike, Facet.VenomBurst));
        var party = PartyBattle.Begin([shadow, Hero()], new Dungeon(5, Route.Shelter, [], [Foe()]), 17);
        var order = new PartyCommand(0, Command.Attack(SkillId.DoubleStrike));
        var preview = Assert.IsType<PartyForecast>(party.Preview(order));
        var privatePage = PartyBattleView.Preview(party, order, preview);
        Assert.True(party.Play(order));
        var spent = Assert.Single(party.Events, e => e.Event.Kind == EventKind.Discharge).Event;
        var wound = Assert.Single(spent.Spent);
        string change = $"Выжать яд · снята 1 доза яда · урон {spent.Amount} · осталось доз яда · 1";
        var log = new Panel();
        PartyBattleView.Events(log, party, party.Events);
        foreach (var panel in new[] { privatePage, log })
        {
            Assert.Contains(panel, line => line.Text.Contains("попаданий 2 → Враг 1 ×2"));
            Assert.Single(panel, line => line.Text.Contains(change));
            Assert.Contains(panel, line => line.Text.Contains($"яд #{wound.Id} · Герой 1"));
        }
        var room = RoomBattle.Capture(party, _ => true);
        Assert.True(room.ValidFor(1));
        var note = Assert.IsType<Line>(BattleNotes.Party(room));
        Assert.Contains($"Выжать яд −{spent.Amount} · яд ×1", note.Fit(39));
    }
}

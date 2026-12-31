using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class BattleNoteTests
{
    [Fact]
    public void MovingTheCursorAtTheRecordedKilnTransitionCannotRepeatTheTurn()
    {
        var run = EchoCheckpoint.Before(12);
        foreach (var decision in EchoCheckpoint.Through(13).Skip(run.History.Count))
        {
            Assert.True(run.Play(decision));
            if (run.LastAction?.Result.Events.Any(e => e.Kind == EventKind.Enrage) == true) break;
        }
        var battle = Assert.IsType<Battle>(run.Battle);
        var history = run.History.ToArray();
        var last = run.LastAction;
        var state = (battle.Life, battle.Enemies[0].Health, battle.Time, battle.HeroReadiness);
        var terminal = new ScriptedTerminal("s", "w", "q") { Width = 42, Height = 16 };
        new BattleScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Повторное сохранение"))).Open();
        Assert.Equal(3, terminal.Frames.Count);
        Assert.All(terminal.Frames, frame =>
            Assert.Single(frame.Split('\n'), line => line.Contains("! Горн без сна → фаза II")));
        Assert.Equal<Decision>(history, run.History);
        Assert.Same(last, run.LastAction);
        Assert.Equal(state, (battle.Life, battle.Enemies[0].Health, battle.Time, battle.HeroReadiness));
    }

    [Theory]
    [InlineData(42, 16, false)]
    [InlineData(42, 16, true)]
    [InlineData(75, 16, true)]
    [InlineData(76, 16, false)]
    [InlineData(120, 36, false)]
    public void TheKilnsPhaseIsReportedOnceFromTheSettledTurnEvenWithoutAnimation(int width, int height, bool ascii)
    {
        var hero = Hero();
        var before = Fight(hero, Foe(EnemyKind.Kiln) with { Health = 250, Readiness = Initiative.Threshold - 1 });
        var move = Command.Attack(SkillId.Basic);
        var preview = new BattleView(hero, before, 17, 0).Build();
        const string change = "Горн без сна → фаза II";
        Assert.DoesNotContain(change, Layout.Render(preview, 0, 0, width, height, false).Text);
        var result = Play(hero, before, move);
        Assert.Single(result.Events, e => e.Kind == EventKind.Enrage);
        var after = result.Next;
        var page = new BattleView(hero, after, 17, 0, new PlayedTurn(before, move, result)).Build();
        var state = (after.Life, after.Enemies[0].Health, after.Time, after.HeroReadiness);
        foreach (int phase in new[] { 1, 2, 3, 0 })
        {
            string frame = Layout.Render(page with { PlayImpact = phase != 0 }, phase, 0, width, height,
                color: false, ascii: ascii, phase: phase).Text;
            var rows = frame.Split('\n');
            Assert.Equal(height, rows.Length);
            Assert.All(rows, line => Assert.True(line.Length < width));
            Assert.DoesNotContain('\u001b', frame);
            Assert.Single(rows, row => row.Contains(ascii ? "Горн без сна > фаза II" : change));
            Assert.Contains("ПРОГНОЗ", frame);
            Assert.Contains("Итог:", frame);
            Assert.Equal(state, (after.Life, after.Enemies[0].Health, after.Time, after.HeroReadiness));
        }
        Assert.Contains(page.Details(page.Options.Count - 1), l => l.Text.Contains("Вторая фаза: Горн без сна"));
        var next = Play(hero, after, Command.Guard);
        var later = new BattleView(hero, next.Next, 17, 0, new PlayedTurn(after, Command.Guard, next)).Build();
        Assert.DoesNotContain(change, Layout.Render(later, 0, 0, width, height, false).Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DuplicateDosesHaveOneReadableSignPerKind(bool ascii)
    {
        var hero = Hero();
        var battle = Fight(hero, Foe());
        battle.Wounds.Apply(Status.Poison, 3, 3);
        battle.Wounds.Apply(Status.Poison, 2, 2);
        battle.Enemies[0].Effects.Apply(Status.Burn, 1, 3);
        var page = new BattleView(hero, battle, 17, 0).Build();
        string frame = Layout.Render(page, 0, 0, 42, 16, color: false, ascii: ascii).Text;
        Assert.Contains(ascii ? "[Я] ядx2" : "[Я] яд×2", frame);
        Assert.Contains("[П] поджог", frame);
        Assert.Equal(2, battle.Wounds.Active.Count);
    }

    private static RoomView View(params RoomEvent[] events)
    {
        RoomHero Member(int seat) => new(seat, $"Свеча {seat + 1}", CharacterClassEnum.Warrior, 80, 100,
            1, 0, 8, 0, false, true, [new RoomEffect(Status.Burn, 3, 2, null)]);
        var foe = new RoomEnemy(0, "Горн без сна", EnemyKind.Kiln, 123, 540, 3, 9, 0, false, []);
        var field = new RoomBattle(12, 4, 3000, 0, [Member(0), Member(1)], [foe], events, false, false, null);
        Assert.True(field.ValidFor(0));
        return new(Guid.NewGuid(), 1, 2, 4, 0, ["Ход · герой 1"], [new MenuChoice("attack", "Удар")], Battle: field);
    }

    private static RoomEvent Event(EventKind kind, int foe = 0, Status? status = null) =>
        new(2000, 0, kind, foe, 7, status, SkillId.Basic, false, null);

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheRoomHighlightsThePhaseRatherThanTheLocalPreview(int width, int height)
    {
        var room = View(Event(EventKind.Strike), Event(EventKind.ThirdPhase), Event(EventKind.Guard, -1));
        string Render(RoomView view) => Layout.Render(PartyTerminal.PageFor(view, null, ["Будущая атака"]),
            0, 0, width, height, false).Text;
        var text = Render(room);
        Assert.Contains("Горн без сна → фаза III", text);
        Assert.Contains("Ход · герой 1", text);
        Assert.Contains("Будущая атака", text);
        Assert.Contains("[П]", text);
        Assert.Equal(text, Render(room with { Sequence = 6 }));
        Assert.DoesNotContain("→ фаза", Render(View(Event(EventKind.Enrage, int.MaxValue))));
        var final = View(Event(EventKind.Death));
        Assert.Contains("Побеждён враг · Горн без сна", Render(final with { FinalBattle = final.Battle, Battle = null }));
    }

    [Theory]
    [InlineData(EventKind.EnemyBlocked, "Блок")]
    [InlineData(EventKind.Interrupted, "Срыв")]
    [InlineData(EventKind.MissedInterrupt, "Метка исчезла")]
    [InlineData(EventKind.Strike, "Удар")]
    [InlineData(EventKind.Afflicted, "Поджог")]
    public void RoomFeedbackNamesTheTargetAndOnlyTheConfirmedEvent(EventKind kind, string note)
    {
        var view = View(Event(kind, status: Status.Burn));
        var page = PartyTerminal.PageFor(view, null, null);
        string frame = Layout.Render(page, 0, 0, 42, 16, false).Text;
        Assert.Contains($"{note} · Горн без сна", frame);
    }

    [Fact]
    public void LethalRoomDamageNamesTheFallenSeatOnceAndIgnoresInvalidSeats()
    {
        var view = View(Event(EventKind.WoundDamage), Event(EventKind.EnemyStrike),
            Event(EventKind.Guard, -1) with { Seat = int.MaxValue });
        var heroes = view.Battle!.Heroes;
        heroes[0] = heroes[0] with { Life = 0 };
        var page = PartyTerminal.PageFor(view, null, null);
        var frame = Layout.Render(page, 0, 0, 120, 36, false).Text;
        Assert.Single(frame.Split('\n'), row => row.Contains("Герой 1 пал"));
        Assert.DoesNotContain("Защита ·", frame);
        Assert.DoesNotContain("Удар ·", frame);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(120, 36)]
    public void TheCurrentPhaseStaysBesideTheBossEvenAfterTheChangeAndWithActiveEffects(int width, int height)
    {
        var view = View();
        var foes = view.Battle!.Enemies;
        foes[0] = foes[0] with { Effects = [new RoomEffect(Status.Shock, 3, 2, null)] };
        var frame = Layout.Render(PartyTerminal.PageFor(view, null, null), 0, 0, width, height, false).Text;
        Assert.Contains(width == 42 ? "В1 III[Ш]" : "Горн без сна III", frame);
        Assert.Contains("[Ш]", frame);
        Assert.DoesNotContain("→ фаза", frame);
    }

    [Fact]
    public void ProvocationAndBurningRemainVisibleTogether()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe());
        battle.Wounds.Apply(Status.Burn, 3, 3);
        battle.Provoker = 0;
        var page = new BattleView(hero, battle, 17, 0).Build();
        string frame = Layout.Render(page, 0, 0, 76, 24, false).Text;
        Assert.Contains("Провокация", frame);
        Assert.Contains("[П] поджог", frame);
    }
}

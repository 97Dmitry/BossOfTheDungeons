using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GuardianEffectTests
{
    [Theory]
    [InlineData(Discipline.Intercept, 3, "урон −3")]
    [InlineData(Discipline.StandFirm, 7, "урон −7")]
    [InlineData(Discipline.Relief, 1, "мана +1")]
    [InlineData(Discipline.LightningRod, 2, "мана +2")]
    [InlineData(Discipline.ShieldRim, 5, "урон −5")]
    [InlineData(Discipline.IronRim, 4, "отражение +4")]
    [InlineData(Discipline.Aftershock, 9, "отражение +9")]
    [InlineData(Discipline.ShieldHook, 1, "блок снят")]
    [InlineData(Discipline.Thunderclap, 2, "шок +2")]
    public void TheJournalAndRecordedTurnExplainTheSameBonusWithoutASecondHit(
        Discipline source, int amount, string effect)
    {
        var before = Fight(Hero(), Foe());
        var result = new Forecast(before,
        [
            new(EventKind.PathEffect, 0, amount) { Source = source },
            new(EventKind.Reflection, 0, 17)
        ]);
        var lines = new Panel();
        BattleLog.Append(lines, result);
        string name = PathTalents.Describe(source).Name;
        Assert.Contains(name, lines[0].Text);
        Assert.Contains(effect, lines[0].Text);
        var summary = CombatCue.Summary(result.Events, before.Enemies);
        Assert.Contains(name, summary);
        Assert.Contains(effect, summary);
        Assert.Equal(17, result.DamageTo(0));
        var film = new TurnFilm(new(before, Command.Guard, result), CharacterClassEnum.Warrior);
        Assert.Equal(EventKind.Reflection, Assert.Single(film.Marks, m => m.Hurts).Event.Kind);
    }

    [Fact]
    public void TheFirstWeakHitSpendsTheInterceptionWithoutReducingDamage()
    {
        var hero = Hero();
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.CampaignDepth));
        foreach (var id in new[] { Discipline.Shelter, Discipline.Mirror, Discipline.Intercept })
            Assert.True(hero.Train(id));
        var before = Fight(hero, Foe(strength: 8), Foe(strength: 8));
        var prediction = Preview(hero, before, Command.Guard);
        Assert.DoesNotContain(prediction.Events, e => e.Kind == EventKind.PathEffect);
        var hint = BattleOrders.GuardHint(hero, hero.Stats(), before.Enemies, prediction.Events, party: false);
        Assert.Contains("первый удар", hint);

        var result = Face(hero, before, Command.Guard, Move.Strike, Move.Strike);
        var effect = Assert.Single(result.Events, e => e.Kind == EventKind.PathEffect);
        Assert.Equal(0, effect.Amount);
        Assert.Null(effect.ProtectedSeat);
        var summary = CombatCue.Summary(result.Events, before.Enemies);
        Assert.Contains("перехват потрачен", summary);
        Assert.DoesNotContain("Герой · защита", summary);
        Assert.Equal([2, 2], result.Events.Where(e => e.Kind == EventKind.EnemyStrike).Select(e => e.Amount));
    }

    [Fact]
    public void BothGuardPreviewsNameTheHookBeforeTheEnemyLosesItsBlock()
    {
        var hero = Hero();
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.CampaignDepth));
        foreach (var id in new[] { Discipline.ShieldBash, Discipline.Counter, Discipline.ShieldRim, Discipline.ShieldHook })
            Assert.True(hero.Train(id));
        Wear(hero, new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 12, ItemRate.Common, []));
        var before = Fight(hero, Foe(blocking: true));
        var view = new BattleView(hero, before, 17, 0);
        int row = view.IndexOfAction(Command.Guard);
        var page = view.Build();
        var orders = BattleOrders.For(hero, before, 17, 0, ActionKind.Attack);
        string hook = PathTalents.Describe(Discipline.ShieldHook).Name;
        Assert.Contains(page.Details(row), line => line.Text.Contains(hook));
        Assert.Contains(hook, orders.Choices[row].Hint);
        Assert.Contains(before.Enemies[0].Name, orders.Choices[row].Hint);
        Assert.True(before.Enemies[0].Blocking);
        var turn = Play(hero, before, Command.Guard);
        Assert.Contains(turn.Events, e => e.Source == Discipline.ShieldHook);
        var journal = new BattleView(hero, turn.Next, 17, 0, new(before, Command.Guard, turn)).Build();
        Assert.Contains(journal.Details(journal.Options.Count - 1), line => line.Text.Contains(hook));
        foreach (var (width, height) in new[] { (42, 16), (75, 24), (76, 16), (120, 36) })
        {
            string frame = Layout.Render(journal, 0, 0, width, height, false, ascii: true).Text;
            Assert.Contains(hook, frame);
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width));
        }
    }

    [Fact]
    public void ThePublicTurnKeepsBothSeatsWhenTheGuardTakesTheMagesHit()
    {
        var guard = Hero();
        var mage = Character.Create("Мира", CharacterClassEnum.Mage);
        var party = PartyBattle.Begin([mage, guard], new Dungeon(5, Route.Shelter, [], [Foe()]), 17);
        party.Report(1,
        [
            new(EventKind.EnemyMove, 0, ExecutedMove: Move.Strike),
            new(EventKind.PathEffect, 0, 0) { Owner = 1, ProtectedSeat = 0, Source = Discipline.Intercept },
            new(EventKind.EnemyStrike, 0, 1),
            new(EventKind.Mana, Amount: 2) { Owner = 1 },
            new(EventKind.PathEffect, 0, 2) { Owner = 1, Source = Discipline.Relief }
        ]);
        var room = RoomBattle.Capture(party, _ => true);
        Assert.True(room.ValidFor(0));
        var entry = Assert.Single(room.Events, e => e.Source == Discipline.Intercept);
        Assert.Equal(1, entry.Seat);
        Assert.Equal(0, entry.ProtectedSeat);
        Assert.Equal(Discipline.Intercept, entry.Source);
        Assert.True((room with { Events = [entry with { ProtectedSeat = null }] }).ValidFor(0));
        var panel = new Panel();
        PartyBattleView.Events(panel, party, party.Events);
        Assert.Contains(panel, line => line.Text.Contains("Герой 2 прикрывает героя 1"));
        Assert.Single(panel, line => line.Text.Contains("мана +2", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Г2 прикрывает Г1", BattleNotes.Party(room)!.Value.Text);
        var film = new PartyFilm(null, room);
        var mark = Assert.Single(film.Marks, m => m.Event.Source == Discipline.Intercept);
        Assert.Equal(~1, mark.Target);
        Assert.Equal(0, mark.Event.ProtectedSeat);
        var track = new FeedbackTrack(_ => { });
        track.Play(film, true);
        Assert.Contains("Дозор → Мира", track.Caption!.Value.Text);

        foreach (var invalid in new[]
        {
            entry with { Seat = -1 }, entry with { Owner = 0 }, entry with { Subject = 1 },
            entry with { ProtectedSeat = 2 }, entry with { ProtectedSeat = 1 },
            entry with { Source = Discipline.None }, entry with { Source = Discipline.IronRim },
            entry with { Kind = EventKind.Strike }, entry with { Amount = -1 },
            entry with { Skill = SkillId.Cover }, entry with { Critical = true },
            entry with { ProtectedSeat = null, Source = Discipline.IronRim },
            entry with { ProtectedSeat = null, Source = Discipline.Thunderclap, Amount = 3 }
        })
            Assert.False((room with { Events = [invalid] }).ValidFor(0));
    }
}

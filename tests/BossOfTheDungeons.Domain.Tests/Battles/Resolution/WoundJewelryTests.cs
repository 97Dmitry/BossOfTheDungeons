using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Status;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class WoundJewelryTests
{
    [Fact]
    public void EvenTwoRingsExtendOnlyBurnOnceAndRemoveTheBaseManaWithOrWithoutFire()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        var ring = Uniques.Get(UniqueId.EmberRing);
        var stats = hero.Stats();
        Wear(hero, ring);
        Wear(hero, ring);
        Assert.Equal(stats.Intelligence + 8, hero.Stats().Intelligence);
        foreach (int turns in new[] { 0, 2, 4, 5, 6 })
        {
            var state = Fight(hero, Foe(life: 3000), Foe(life: 3000));
            state.Mana = 0;
            foreach (var enemy in state.Enemies)
            {
                enemy.Effects.Apply(Burn, 1, turns);
                enemy.Effects.Apply(Poison, 1, 3);
                enemy.Effects.Apply(Bleed, 1, 3);
            }
            var turn = Play(hero, state, Command.Guard);
            Assert.Equal(0, turn.Next.Mana);
            Assert.Equal(turns is > 0 and < 5 ? 2 : 0, turn.Events.Count(e => e.Kind == EventKind.Extend));
            foreach (var enemy in turn.Next.Enemies)
            {
                Assert.Equal(turns < 5 ? turns : turns - 1,
                    enemy.Effects.Active.SingleOrDefault(e => e.Kind == Burn)?.Turns ?? 0);
                Assert.All(enemy.Effects.Active.Where(e => e.Kind != Burn), e => Assert.Equal(2, e.Turns));
            }
        }
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.Inventory.Unequip(Slot.Ring1));
        Assert.Equal(0, hero.GuardManaGain);
        Assert.True(hero.Inventory.Unequip(Slot.Ring2));
        Assert.Equal(3, hero.GuardManaGain);
    }

    [Fact]
    public void TheRingPreservesExtraManaRespectsRiposteAndExtendsBeforeButNotAfterReactions()
    {
        var raider = TrainingExamples.Veteran(CharacterClassEnum.Shadow);
        Assert.True(raider.Specialize(Ascendancy.Raider, 4));
        Wear(raider, Uniques.Get(UniqueId.EmberRing));
        Assert.Equal(2, raider.GuardManaGain);
        foreach (var t in new[] { Talent.Vigor, Talent.Plates, Talent.Shelter, Talent.Riposte })
            Assert.True(raider.Learn(t));
        Assert.Equal(0, raider.GuardManaGain);

        var hero = TrainingExamples.Veteran(CharacterClassEnum.Thief);
        hero.GuardiansDefeated = 1;
        Assert.True(hero.Specialize(Ascendancy.Acrobat, 4));
        Assert.True(hero.Train(Discipline.Balance));
        Wear(hero, Uniques.Get(UniqueId.EmberRing));
        Assert.Equal(2, hero.GuardManaGain);
        hero.Study(SkillId.FireBall);
        Assert.True(hero.SetSkill(2, SkillId.FireBall));
        Assert.True(hero.Link(Support.OnGuard, SkillId.FireBall));
        Assert.True(hero.ActiveSet.Attune(Aura.Resonance));
        var opening = Fight(hero, Foe(), Foe());
        opening.Enemies[0].Effects.Apply(Burn, 100, 1);
        opening.Mana = 1;
        var turn = Play(hero, opening, Command.Guard);
        Assert.Equal(0, turn.Next.Mana);
        Assert.Equal([EventKind.Extend, EventKind.Mana, EventKind.Reaction],
            turn.Events.Where(e => e.Kind is EventKind.Extend or EventKind.Mana or EventKind.Reaction).Select(e => e.Kind));
        Assert.Equal(2, Assert.Single(turn.Next.Enemies[0].Effects.Active).Turns);
        Assert.Equal(3, Assert.Single(turn.Next.Enemies[1].Effects.Active).Turns);
    }

    [Fact]
    public void FangsCopyTheFirstAcceptedDoseToTheFirstOtherLivingEnemyOnlyOncePerCast()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Shadow);
        Wear(hero, Uniques.Get(UniqueId.TwinFangs));
        var fight = Fight(hero, Foe(life: 3000), Foe(life: 3000), Foe(life: 3000), Foe(life: 3000));
        fight.Enemies[0].Health = 0;
        var command = Command.Attack(SkillId.DoubleStrike, 2);
        var turn = Play(hero, fight, command);
        var copy = Assert.Single(turn.Events, e => e.Kind == EventKind.CopiedPoison);
        Assert.Equal(1, copy.Subject);
        Assert.Equal(2, copy.Amount);
        var doses = turn.Next.Enemies[2].Effects.Active;
        Assert.Equal(2, doses.Count);
        Assert.Equal(doses[0] with { Turns = 2 }, Assert.Single(turn.Next.Enemies[1].Effects.Active));
        Assert.Empty(turn.Next.Enemies[3].Effects.Active);
        Assert.Empty(fight.Enemies[1].Effects.Active);
        Assert.Equal([EventKind.Afflicted, EventKind.CopiedPoison, EventKind.Afflicted],
            turn.Events.Where(e => e.Kind is EventKind.CopiedPoison or EventKind.Afflicted).Select(e => e.Kind));
        Assert.True(hero.Inventory.Unequip(Slot.Amulet));
        Assert.DoesNotContain(Play(hero, fight, command).Events, e => e.Kind == EventKind.CopiedPoison);
    }

    [Fact]
    public void FangsDoNotFallThroughOnRejectionAndNeverTriggerFromAreaReactionsOrFatalHits()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Shadow);
        Wear(hero, Uniques.Get(UniqueId.TwinFangs));
        var command = Command.Attack(SkillId.DoubleStrike);
        void NoCopy(Battle battle, Command move) =>
            Assert.DoesNotContain(Play(hero, battle, move).Events, e => e.Kind == EventKind.CopiedPoison);
        NoCopy(Fight(hero, Foe()), command);
        NoCopy(Fight(hero, Foe(life: 1), Foe()), command);
        foreach (int slot in new[] { 0, 1 })
        {
            var state = Fight(hero, Foe(life: 5000), Foe(life: 5000), Foe());
            for (int i = 0; i < Effects.PoisonCap; i++) state.Enemies[slot].Effects.Apply(Poison, 200, 4);
            NoCopy(state, command);
        }
        Assert.True(hero.Link(Support.Fan, command.Skill));
        NoCopy(Fight(hero, Foe(), Foe()), command);
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.Unlink(Support.Fan));
        Assert.True(hero.Link(Support.OnGuard, command.Skill));
        var turn = Play(hero, Fight(hero, Foe(), Foe()), Command.Guard);
        Assert.Single(turn.Events, e => e.Kind == EventKind.Reaction);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.CopiedPoison);
    }
}

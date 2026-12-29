using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class CoordinatedEnemyTests
{
    private static readonly Command Hit = Command.Attack(SkillId.Basic);

    private static int ReadyIn(int time, float speed) => Initiative.Threshold - time * Initiative.Rate(speed);

    private static Battle Open(Character hero, int seed, int first, int depth, params Enemy[] enemies)
    {
        hero.Tactical = true;
        var room = new Dungeon(depth, enemies[0].Boss ? Route.Boss : Route.Shelter, [], enemies);
        var battle = Battle.Begin(hero, room);
        battle.HeroReadiness = ReadyIn(first, battle.HeroInitiative);
        return Combat.Open(hero, battle, seed);
    }

    private static Enemy Ready(Enemy enemy, int first) =>
        enemy with { Readiness = ReadyIn(first, enemy.Initiative) };

    private static Forecast PlayToInput(Character hero, Battle before, int seed, Command command)
    {
        var combat = new Combat(hero, before, seed);
        var preview = combat.Preview(command);
        Assert.NotNull(preview);
        var turn = combat.Commit(command);
        Assert.NotNull(turn);
        Assert.Equal(preview.Events, turn.Events.Take(preview.Events.Count));
        return turn;
    }

    private static Battle Boost(Character hero, EnemyKind boss)
    {
        var enemy = Foe(boss, life: 4000, strength: boss == EnemyKind.Kiln ? 20 : 32)
            with
        { Enraged = true, ThirdPhase = true, Health = 1000 };
        if (boss == EnemyKind.Kiln)
        {
            var hot = Open(hero, 1, 100, 12, Ready(enemy, 1));
            Assert.Contains(hot.OpeningEvents, e => e.ExecutedMove == Move.Burn);
            Assert.Equal(2001, hot.Enemies[0].BoostUntil);
            return hot;
        }

        hero.Tactical = true;
        hero.Study(SkillId.Slow);
        Assert.True(hero.SetSkill(1, SkillId.Slow));
        enemy.Resonance = DamageType.PhysicalDamage;
        var first = Open(hero, 1, 1, 16, Ready(enemy, 200));
        var repeat = PlayToInput(hero, first, 1, Hit);
        Assert.Contains(repeat.Events, e => e.Kind == EventKind.Resonance);
        Assert.Contains(repeat.Events, e => e.ExecutedMove == Move.Siphon);
        Assert.Equal(2200, repeat.Next.Enemies[0].BoostUntil);
        return repeat.Next;
    }

    [Theory]
    [InlineData(EnemyKind.Kiln, SkillId.Basic, Move.Flare, 76, 76, 76)]
    [InlineData(EnemyKind.Ringer, SkillId.Slow, Move.Toll, 48, 56, 65)]
    public void GuardOrInterruptAfterTheGuardianEarnsItsBoost(EnemyKind kind, SkillId skill,
        Move heavy, int guardedLife, int controlGuardedLife, int interruptedLife)
    {
        var hero = Hero();
        var charged = Boost(hero, kind);
        var control = charged.Copy();
        control.Enemies[0].BoostUntil = 0;
        foreach (var before in new[] { charged, control })
        {
            var attack = PlayToInput(hero, before, 1, Command.Attack(skill));
            var guard = PlayToInput(hero, before, 1, Command.Guard);
            var interrupt = PlayToInput(hero, before, 1, Command.Interrupt(skill));
            bool boosted = before.Enemies[0].BoostUntil > 0;
            Assert.Contains(attack.Events, e => e.ExecutedMove == heavy);
            Assert.Equal(boosted ? 0 : 12, attack.Next.Life);
            Move guardResponse = kind == EnemyKind.Kiln ? Move.Block : boosted ? Move.Toll : Move.Siphon;
            Assert.Contains(guard.Events, e => e.ExecutedMove == guardResponse);
            Assert.Equal(boosted ? guardedLife : controlGuardedLife, guard.Next.Life);
            Assert.Single(interrupt.Events, e => e.InterruptedMove == heavy);
            Assert.Equal(interruptedLife, interrupt.Next.Life);
            Assert.True(interrupt.Next.InterruptSpent);
            Assert.Equal(0, interrupt.Next.Enemies[0].BoostUntil);
            Assert.Equal(0, attack.Next.Enemies[0].BoostUntil);
        }
    }

    [Theory]
    [InlineData(EnemyKind.Oracle, 11, 26, 7, EventKind.AidPower)]
    [InlineData(EnemyKind.Leech, 0, 36, 5, EventKind.AidDrain)]
    public void GuardOrKillTheSourceBeforeTheRecipientActs(EnemyKind kind, int seed,
        int exposedLife, int exposedMana, EventKind effect)
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        var source = Ready(Foe(kind, life: 1), 1);
        var ally = Ready(Foe(EnemyKind.Revenant, strength: 40) with { Energy = 0 }, 3);
        var linked = Open(hero, seed, 2, 9, source, ally);
        Assert.Equal(0, linked.Enemies[1].AllySource);
        Assert.Equal(2001, linked.Enemies[1].AidUntil);
        Assert.Single(linked.OpeningEvents, e => e.ExecutedMove == Move.Aid && e.Amount == 1);

        var control = linked.Copy();
        control.Enemies[1].BreakAid();
        foreach (var before in new[] { linked, control })
        {
            var guard = PlayToInput(hero, before, seed, Command.Guard);
            var kill = PlayToInput(hero, before, seed, Hit);
            var ignore = PlayToInput(hero, before, seed, Command.Attack(SkillId.Basic, 1));
            Assert.Equal((65, 7), (guard.Next.Life, guard.Next.Mana));
            Assert.Equal((36, 7), (kill.Next.Life, kill.Next.Mana));
            Assert.False(kill.Next.Enemies[0].Alive);
            bool active = before.Enemies[1].AllySource != null;
            Assert.Equal(active ? (exposedLife, exposedMana) : (36, 7), (ignore.Next.Life, ignore.Next.Mana));
            Assert.Equal(active, ignore.Events.Any(e => e.Kind == effect));
            Assert.DoesNotContain(guard.Events, e => e.Kind == effect);
            Assert.DoesNotContain(kill.Events, e => e.Kind == effect);
            foreach (var attempt in new[] { guard, kill, ignore })
            {
                Assert.Equal(912, attempt.Next.Time);
                Assert.Single(attempt.Events, e => e.Subject == 1 && e.ExecutedMove == Move.Strike);
                Assert.Null(attempt.Next.Enemies[1].AllySource);
            }
        }
        Assert.Equal(0, linked.Enemies[1].AllySource);
    }

    [Fact]
    public void SpendingGuardAgainstTheWeakerTwinCostsMoreOnTheSecondTurn()
    {
        var hero = Hero();
        var kiln = Ready(Foe(EnemyKind.Kiln, life: 4000, strength: 18)
            with
        { Enraged = true, ThirdPhase = true, Health = 1000 }, 1);
        var bell = Ready(Foe(EnemyKind.Ringer, strength: 3) with { Energy = 0 }, 150);
        var hot = Open(hero, 1, 10, 24, kiln, bell);
        Assert.Equal(2001, hot.Enemies[0].BoostUntil);
        var control = hot.Copy();
        control.Enemies[0].BoostUntil = 0;
        foreach (var before in new[] { hot, control })
        {
            var early = PlayToInput(hero, before, 1, Command.Guard).Next;
            var late = PlayToInput(hero, before, 1, Hit).Next;
            Assert.Equal((77, 76), (early.Life, late.Life));
            Assert.Null(new Combat(hero, early, 1).Preview(Command.Guard));
            var exposed = PlayToInput(hero, early, 1, Hit);
            var guarded = PlayToInput(hero, late, 1, Command.Guard);
            Assert.Equal(before.Enemies[0].BoostUntil > 0 ? 0 : 10, exposed.Next.Life);
            Assert.Equal(71, guarded.Next.Life);
            Assert.Contains(exposed.Events, e => e.ExecutedMove == Move.Flare);
            Assert.Contains(exposed.Events, e => e.ExecutedMove == Move.Toll);
        }
    }

    [Theory]
    [InlineData(EnemyKind.Oracle)]
    [InlineData(EnemyKind.Leech)]
    [InlineData(EnemyKind.Kiln)]
    [InlineData(EnemyKind.Ringer)]
    public void EffectsExpiringExactlyAtReadinessAreAlreadyGone(EnemyKind kind)
    {
        var hero = Hero();
        bool boost = Bestiary.Get(kind).Boss;
        Battle Resolve(int until)
        {
            var actor = Ready(Foe(boost ? kind : EnemyKind.Revenant, strength: 12), 500);
            if (!boost)
            {
                actor.Energy = 0;
                actor.AllySource = 1;
                actor.AidUntil = until;
                return Open(hero, 1, 600, 9, actor, Foe(kind));
            }
            actor.Enraged = actor.ThirdPhase = true;
            actor.Health = 125;
            actor.BoostUntil = until;
            hero.Tactical = true;
            var battle = Fight(hero, actor);
            battle.HeroReadiness = ReadyIn(600, battle.HeroInitiative);
            battle.Wounds.Apply(Status.Burn, 1, 1);
            return Combat.Open(hero, battle, 1);
        }
        var expired = Resolve(500);
        var active = Resolve(501);
        Assert.Equal(600, active.Time);
        Assert.Equal(600, expired.Time);
        Assert.Equal(expired.OpeningEvents[0].ExecutedMove, active.OpeningEvents[0].ExecutedMove);
        if (kind == EnemyKind.Leech) Assert.Equal(expired.Mana - 2, active.Mana);
        else Assert.True(expired.Life > active.Life);
        Assert.Null(active.Enemies[0].AllySource);
        Assert.Equal(0, active.Enemies[0].BoostUntil);
    }

    [Fact]
    public void BothTwinsAdvanceIndependentlyAtExactlyHalfAndQuarterHealth()
    {
        var hero = Hero();
        var kiln = Ready(Foe(EnemyKind.Kiln) with { Enraged = true, Health = 125, Energy = 0 }, 500);
        var bell = Ready(Foe(EnemyKind.Ringer) with { Health = 250, Energy = 0 }, 500);
        var turn = Open(hero, 7, 600, 24, kiln, bell);
        Assert.Equal([3, 2], turn.Enemies.Select(e => e.Phase));
        Assert.Single(turn.OpeningEvents, e => e.Subject == 0 && e.Kind == EventKind.ThirdPhase);
        Assert.Single(turn.OpeningEvents, e => e.Subject == 1 && e.Kind == EventKind.Enrage);
        Assert.All(turn.Enemies, e => Assert.Equal(1, e.TurnsTaken));
    }

    [Fact]
    public void ReflectedDeathCancelsTheTransitionAndOnlyPassesTheOrdinaryLegacy()
    {
        var hero = Hero();
        Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.BossInterval));
        var kiln = Ready(Foe(EnemyKind.Kiln) with { Enraged = true, Health = 1, Energy = 0 }, 2);
        var bell = Ready(Foe(EnemyKind.Ringer) with { Energy = 0 }, 200);
        var turn = PlayToInput(hero, Open(hero, 1, 1, 24, kiln, bell), 1, Command.Guard);
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Reflection);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.ThirdPhase);
        Assert.False(turn.Next.Enemies[0].Alive);
        Assert.Equal(Status.Burn, turn.Next.Enemies[1].Inherited);
        Assert.Equal(0, turn.Next.Enemies[1].BoostUntil);
    }

    [Fact]
    public void PoisonKillingTheSourceAtReadinessCancelsTheBonusBeforeTheStrike()
    {
        var hero = Hero();
        var source = Foe(EnemyKind.Oracle, life: 1);
        source.Effects.Apply(Status.Poison, 10, 1, nextAt: 500);
        var ally = Ready(Foe(EnemyKind.Revenant) with { Energy = 0, AllySource = 0, AidUntil = 1500 }, 500);
        var turn = Open(hero, 1, 600, 9, source, ally);
        Assert.False(turn.Enemies[0].Alive);
        Assert.Null(turn.Enemies[1].AllySource);
        Assert.Single(turn.OpeningEvents, e => e.Subject == 1 && e.ExecutedMove == Move.Strike);
        Assert.DoesNotContain(turn.OpeningEvents, e => e.Kind == EventKind.AidPower);
    }

    [Theory]
    [InlineData(EnemyKind.Revenant, Move.Block)]
    [InlineData(EnemyKind.Oracle, Move.Aid)]
    public void ADefensiveOrSupportMoveConsumesTheLink(EnemyKind kind, Move expected)
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        var actor = Ready(Foe(kind) with { Health = 100, AllySource = 1, AidUntil = 2000 }, 2);
        var before = Open(hero, 1, 1, 9, actor, Foe(EnemyKind.Leech));
        var turn = PlayToInput(hero, before, 1, Command.Guard);
        Assert.Single(turn.Events, e => e.Subject == 0 && e.ExecutedMove == expected);
        Assert.Null(turn.Next.Enemies[0].AllySource);
        Assert.Equal(0, turn.Next.Enemies[0].AidUntil);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.AidDrain);
        if (expected == Move.Aid) Assert.Equal(0, turn.Next.Enemies[1].AllySource);
        else Assert.True(turn.Next.Enemies[0].Blocking);
    }

    [Fact]
    public void AChainOfExplosionsBreaksTheLinkBeforeTheRecipientActs()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        Assert.True(hero.Specialize(Ascendancy.Necromancer, Dungeon.BossInterval));
        hero.GuardiansDefeated = 2;
        Assert.True(hero.Train(Discipline.Tithe));
        Assert.True(hero.Train(Discipline.Detonation));
        var fuse = Ready(Foe(EnemyKind.Hound, life: 500) with { Health = 1 }, 100);
        var source = Ready(Foe(EnemyKind.Oracle) with { Health = 1 }, 100);
        var survivor = Ready(Foe(EnemyKind.Revenant, life: 2000) with { AllySource = 1, AidUntil = 1500 }, 100);
        var state = Open(hero, 2, 1, 9, fuse, source, survivor);
        var turn = PlayToInput(hero, state, 2, Hit);
        Assert.Equal(2, turn.Events.Count(e => e.Kind == EventKind.Death));
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Explosion && e.Subject == 1);
        Assert.All(turn.Next.Enemies, e => Assert.Null(e.AllySource));
        Assert.Equal(2, Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyMove).Subject);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.AidPower);
    }
}

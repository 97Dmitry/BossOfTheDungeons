using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class CatalystTests
{
    [Fact]
    public void BulwarkProtectsHitsButNotWoundsAndHasThreeCounters()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Warrior);
        Forecast Hit(Catalyst aura, bool fractured = false)
        {
            var target = Foe();
            if (fractured) target.Effects.Apply(Status.Fracture, 0, 2);
            return Play(hero, Fight(hero, target, Foe() with { Catalyst = aura }), Command.Attack(SkillId.SteelStrike));
        }
        var plain = Hit(Catalyst.None);
        var guarded = Hit(Catalyst.Bulwark);
        Assert.True(guarded.DamageTo(0) < plain.DamageTo(0));
        Assert.Equal(plain.Events.Single(e => e.Kind == EventKind.Ailment),
            guarded.Events.Single(e => e.Kind == EventKind.Ailment));
        Assert.Equal(plain.DamageTo(0), Hit(Catalyst.Bulwark, true).DamageTo(0));
        foreach (var id in Talents.ShortestPath(Talent.HalfSword, hero.Learned)) Assert.True(hero.Learn(id));
        Assert.Equal(Hit(Catalyst.None).DamageTo(0), Hit(Catalyst.Bulwark).DamageTo(0));
        var mage = Hero(CharacterClassEnum.Mage);
        int Fire(Catalyst aura) => Play(mage, Fight(mage, Foe(), Foe() with { Catalyst = aura }),
            Command.Attack(SkillId.FireBall)).DamageTo(0);
        Assert.Equal(Fire(Catalyst.None), Fire(Catalyst.Bulwark));
    }

    [Fact]
    public void VeilLastsForTheCastThatKillsTheBearerButNotForTheReaction()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        Assert.True(hero.Link(Support.OnKill, SkillId.Storm));
        Forecast Cast(Catalyst aura, int target) => Play(hero,
            Fight(hero, Foe(life: 1) with { Catalyst = aura }, Foe()), Command.Attack(SkillId.FireBall, target));
        int[] Strikes(Forecast f) => f.Events.Where(e => e.Subject == 1 && e.Kind == EventKind.Strike)
            .Select(e => e.Amount).ToArray();
        var plain = Strikes(Cast(Catalyst.None, 0));
        var protectedHits = Strikes(Cast(Catalyst.Veil, 0));
        Assert.Equal(2, protectedHits.Length);
        Assert.True(protectedHits[0] < plain[0]);
        Assert.Equal(plain[1], protectedHits[1]);
        Assert.Equal(plain, Strikes(Cast(Catalyst.Veil, 1)));
    }

    [Theory]
    [InlineData(0, false, false, true)]
    [InlineData(1, false, false, false)]
    [InlineData(2, false, false, false)]
    [InlineData(0, true, false, false)]
    [InlineData(0, false, true, false)]
    public void PurgeFollowsAllTicksAndDeaths(int shock, bool dying, bool explosion, bool purges)
    {
        var hero = Hero();
        if (explosion) Wear(hero, Relic.Bell);
        var bearer = Foe(life: dying || explosion ? 2 : 500) with { Catalyst = Catalyst.Purifier };
        bearer.Effects.Apply(Status.Shock, 0, shock);
        if (dying) bearer.Effects.Apply(Status.Poison, 10, 3);
        var target = Foe();
        foreach (var status in Enum.GetValues<Status>()) target.Effects.Apply(status, 4, 3);
        var fuse = Foe(life: 100);
        if (explosion) fuse.Effects.Apply(Status.Poison, 150, 2);
        var result = Play(hero, Fight(hero, bearer, target, fuse), Command.Guard);
        Assert.Contains(result.Events, e => e.Kind == EventKind.Ailment && e.Subject == 1);
        Assert.Equal(purges, result.Events.Any(e => e.Kind == EventKind.Purge));
        var effects = result.Next.Enemies[1].Effects;
        Assert.Equal(purges ? 0 : 3, effects.Active.Count(e => e.Damaging));
        Assert.True(effects.Has(Status.Fracture) && effects.Has(Status.Shock));
    }

    [Theory]
    [InlineData(EnemyKind.Bran, Status.Fracture, Move.Sentence)]
    [InlineData(EnemyKind.Iva, Status.Shock, Move.Exile)]
    [InlineData(EnemyKind.Roy, Status.Bleed, Move.GlassHail)]
    public void AWellTimedWoundWeakensTheAnnouncedAttack(EnemyKind kind, Status counter, Move move)
    {
        var hero = Hero();
        int Damage(int turns, Command command)
        {
            var foe = Foe(kind, step: Bestiary.Get(kind).Pattern.IndexOf(move));
            foe.Effects.Apply(counter, 1, turns);
            var battle = Fight(hero, foe);
            Assert.False(battle.CanInterrupt(0));
            return Play(hero, battle, command).Events.Single(e => e.Kind == EventKind.EnemyStrike).Amount;
        }
        var full = Damage(0, Command.Attack(SkillId.Basic));
        Assert.Equal(full, Damage(1, Command.Attack(SkillId.Basic)));
        Assert.True(full > Damage(2, Command.Attack(SkillId.Basic)));
        Assert.True(full > Damage(0, Command.Guard));
    }
}

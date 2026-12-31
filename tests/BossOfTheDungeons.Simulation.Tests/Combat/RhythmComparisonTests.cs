namespace BossOfTheDungeons.Tests.Simulation;

public sealed class RhythmComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Ascendancy.Berserker)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void EmpoweredCastsKeepManaAndChargeWithinLimitsForEachAura(CharacterClassEnum heroClass, Ascendancy path)
    {
        var build = Build.For(path);
        var openings = Enumerable.Range(700, 16).Select(seed =>
            new Expedition(heroClass, seed, Strategy.Tactical, build).Play())
            .SelectMany(run => Enumerable.Range(1, run.Depth / Dungeon.BossInterval)
                .Select(n => new BattleReview(run, n * Dungeon.BossInterval))).ToArray();
        Assert.NotEmpty(openings);
        foreach (var aura in Auras.For(inParty: false))
        {
            int won = 0, baseWon = 0, saved = 0, lost = 0, casts = 0, missed = 0;
            foreach (var opening in openings)
            {
                var hero = opening.Hero;
                if (hero.ActiveSet.Aura != Aura.None) Assert.True(hero.ActiveSet.Attune(Aura.None));
                var control = Fight(hero, opening, false);
                if (aura != Aura.None) Assert.True(hero.ActiveSet.Attune(aura));
                var variant = Fight(hero, opening, true);
                if (control.Won) baseWon++;
                if (variant.Won) won++;
                if (variant.Won && !control.Won) saved++;
                if (control.Won && !variant.Won) lost++;
            }
            Assert.True(casts > 0);
            output.WriteLine($"{path} {aura}: {openings.Length} gates, {baseWon} → {won} (+{saved} -{lost}), " +
                $"{casts} buffs, {missed} missed reactions");

            Battle Fight(Character hero, BattleReview opening, bool empower)
            {
                var battle = Combat.Open(hero, Battle.Begin(hero, opening.Opening.Room), opening.Seed);
                while (!battle.Over)
                {
                    var move = Expedition.Move(hero, battle, opening.Seed, Strategy.Tactical, interrupt: true, empower: empower);
                    var turn = new Combat(hero, battle, opening.Seed).Commit(move)!;
                    if (move.Kind == ActionKind.Empower) casts++;
                    if (empower && turn.Events.Any(e => e.Kind == EventKind.ReactionMissed)) missed++;
                    battle = turn.Next;
                    Assert.InRange(battle.Mana, 0, hero.Stats().Mana);
                    Assert.InRange(battle.Charge, 0, Rhythm.For(hero.Class).Limit);
                }
                return battle;
            }
        }
    }
}

using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class GrimoireComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void AffordableSkillCombinationsProduceAtLeastNineHundredDistinctBattleOutcomes(CharacterClassEnum heroClass)
    {
        int legal = 0, affordable = 0;
        var results = new HashSet<string>();
        foreach (var id in Skill.Ordinary.Concat(Grimoire.All))
        {
            foreach (var facet in Facets.Options(id))
                foreach (var links in Combinations(id))
                {
                    var hero = Hero(heroClass);
                    hero.GainExperience(5000);
                    if (!hero.Knows(id)) hero.Study(id);
                    if (!hero.Skills.Contains(id)) Assert.True(hero.SetSkill(0, id));
                    foreach (var link in links) Assert.True(hero.Link(link, id));
                    if (facet != Facet.None)
                    {
                        if (Facets.Blocked(hero.ActiveSet, id, facet) != null) continue;
                        Assert.True(hero.ActiveSet.Shape(id, facet));
                    }
                    legal++;
                    var clean = Fight(hero, Foe(life: 900));
                    if (new Combat(hero, clean, 7).Preview(Command.Attack(id)) == null) continue;
                    affordable++;
                    var crowded = Fight(hero, Foe(life: 900), Foe(EnemyKind.Ringer, life: 900));
                    crowded.Life /= 2;
                    crowded.Guarded = true;
                    crowded.Wounds.Apply(Status.Poison, 7, 3);
                    foreach (var status in Enum.GetValues<Status>()) crowded.Enemies[0].Effects.Apply(status, 6, 3);
                    var weak = Fight(hero, Foe(life: 1), Foe(life: 900));
                    results.Add(Outcome(Play(hero, clean, Command.Attack(id), 7)) + "/" +
                        Outcome(Play(hero, crowded, Command.Attack(id), 17)) + "/" +
                        Outcome(Play(hero, weak, Command.Attack(SkillId.Basic))) + "/" +
                        Outcome(Play(hero, clean, Command.Guard)));
                }
        }
        output.WriteLine($"{heroClass}: legal {legal}, affordable {affordable}, distinct {results.Count}.");
        Assert.True(affordable >= 2000);
        Assert.True(results.Count >= 900);
    }

    // No permutations: check both insertion orders, keep exactly one accepted order.
    private static IEnumerable<Support[]> Combinations(SkillId id)
    {
        yield return [];
        foreach (var a in Enum.GetValues<Support>())
        {
            bool valid = Skill.Compatible(a, id, [], Character.LevelCap);
            if (valid) yield return [a];
            foreach (var b in Enum.GetValues<Support>().Where(b => b > a))
            {
                if (valid && Skill.Compatible(b, id, [a], Character.LevelCap)) yield return [a, b];
                else if (Skill.Compatible(b, id, [], Character.LevelCap) &&
                    Skill.Compatible(a, id, [b], Character.LevelCap)) yield return [b, a];
            }
        }
    }

    // Exclude names, choices and event labels. Only end-of-round state distinguishes two plans.
    private static string Outcome(Forecast turn)
    {
        var battle = turn.Next;
        string Body(int life, Effects effects) => $"{life}:{string.Join(',', effects.Active.OrderBy(e => e.Kind))}";
        return $"{Body(battle.Life, battle.Wounds)}:{battle.Mana}:{battle.Barrier}:" +
            string.Join(';', battle.Enemies.Select(e => Body(e.Health, e.Effects)));
    }
}

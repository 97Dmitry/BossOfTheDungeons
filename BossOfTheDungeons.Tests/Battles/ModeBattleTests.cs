namespace BossOfTheDungeons.Tests.Battles;

public sealed class ModeBattleTests
{
    [Fact]
    public void NoFlaskCannotSpendAChargeEvenWhenItIsTheOnlyWayToSurvive()
    {
        var ordinary = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 37);
        var challenge = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 37,
            new RunRules(RunMode.Challenge, ChallengeId.NoFlask));
        var state = Arena.Fight(ordinary.Hero, Arena.Foe(life: 2000));
        state.HeroReadiness = Initiative.Threshold;
        state.Life = 1;
        state.Wounds.Apply(Status.Poison, 20, 1);
        var normal = new Combat(ordinary.Hero, state, ordinary.Seed);
        var limited = new Combat(challenge.Hero, state, challenge.Seed);
        var drink = normal.Commit(Command.Flask)!.Next;
        Assert.True(drink.Life > 1);
        Assert.Empty(drink.Wounds.Active);
        Assert.Equal(state.Time, drink.Time);
        Assert.Equal(state.Flasks - 1, drink.Flasks);
        Assert.Contains("Без фляги", limited.Blocked(Command.Flask));
        Assert.Null(limited.Preview(Command.Flask));
        Assert.Null(limited.Commit(Command.Flask));

        Command[] choices = [Command.Guard, Command.Attack(SkillId.Basic), .. challenge.Hero.Skills.Select(id => Command.Attack(id))];
        foreach (var choice in choices)
        {
            Assert.Equal(0, normal.Commit(choice)!.Next.Life);
            Assert.Equal(0, limited.Commit(choice)!.Next.Life);
        }
        Assert.True(new Combat(ordinary.Hero, drink, ordinary.Seed).Commit(Command.Guard)!.Next.Life > 0);
        Assert.Equal(1, state.Life);
        Assert.True(state.Wounds.Has(Status.Poison));
        Assert.Equal(Character.MaxFlasks, state.Flasks);
    }
}

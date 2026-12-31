using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class WorkshopTrialTests
{
    [Fact]
    public void HazardsUseTheSameOpeningAndStatModifiersAsTheCampaign()
    {
        var encounter = new WorkshopEncounter(3, [Hazard.Fury, Hazard.Vitality, Hazard.Silence, Hazard.Miasma],
            [new(EnemyKind.Guard, 45, 10), new(EnemyKind.Bear, 100, 8)]);
        var trial = new WorkshopTrial(37, encounter);
        var opening = trial.Battle;

        Assert.Equal(CharacterClassEnum.Warrior, trial.Hero.Class);
        Assert.Equal(3, opening.Room.Depth);
        Assert.Equal(trial.Hero.Stats().Mana / 2, opening.Mana);
        Assert.True(opening.Wounds.Has(Status.Poison));
        Assert.True(opening.HeroReadiness >= Initiative.Threshold);
        Assert.Equal(59, opening.Enemies[0].MaxHealth);
        Assert.Equal(13, opening.Enemies[0].Strength);
        Assert.Equal(130, opening.Enemies[1].Health);
        Assert.Equal(10, opening.Enemies[1].Strength);
        Assert.Equal(Bestiary.Get(EnemyKind.Bear).Defense, opening.Enemies[1].Defense);
        var command = Command.Attack(SkillId.Basic, 1);
        var preview = new Combat(trial.Hero, opening, 37).Preview(command)!;
        Assert.True(trial.Play(command));
        Assert.Same(opening, trial.LastAction!.Before);
        Assert.Same(trial.Battle, trial.LastAction.Result.Next);
        Assert.Equal(command, trial.LastAction.Command);
        Assert.Equal(preview.DamageTo(1), trial.LastAction.Result.DamageTo(1));
        Assert.True(trial.Battle.Time > opening.Time);
        Assert.Equal(130, opening.Enemies[1].Health);
        Assert.Equal(100, encounter.Enemies[1].Life);
    }

    [Fact]
    public void OpeningDefeatEndsTheAttemptBeforeAnyDecision()
    {
        var trial = new WorkshopTrial(37, new(1, [], [new(EnemyKind.Hound, 5, 200)]));
        Assert.True(trial.Finished);
        Assert.False(trial.Hero.Alive);
        Assert.NotEmpty(trial.Battle.OpeningEvents);
        Assert.Null(trial.LastAction);
        Assert.False(trial.Play(Command.Guard));
        Assert.False(trial.Take(new(1, 0, 0, 100, []), null));
        Assert.Null(trial.LastReward);
    }

    [Fact]
    public void TakingAnExitHealsBeforeTheNewOpeningAndPaysOnce()
    {
        var encounter = new WorkshopEncounter(1, [], [new(EnemyKind.Hound, 1, 10)]);
        var trial = new WorkshopTrial(37, encounter);
        var before = trial.Battle;
        int gold = trial.Hero.Gold;
        var prize = new Rewards(7, 0, 0, 100, []);
        Assert.True(before.Life < trial.Hero.Health);
        Assert.False(trial.Take(prize, null));
        Assert.True(trial.Play(Command.Attack(SkillId.Basic)));
        Assert.True(trial.Battle.Won);
        Assert.False(trial.Finished);
        Assert.Equal(trial.Battle.Life, trial.Hero.Health);
        Assert.Equal(gold, trial.Hero.Gold);

        Assert.True(trial.Take(prize, encounter));
        Assert.False(trial.Take(prize, null));
        Assert.Equal(gold + 7, trial.Hero.Gold);
        Assert.Equal(before.Life, trial.Battle.Life);
        Assert.NotSame(before.Enemies[0], trial.Battle.Enemies[0]);
        Assert.Null(trial.LastAction);
        Assert.True(trial.Play(Command.Attack(SkillId.Basic)));
        Assert.True(trial.Take(prize, null));
        Assert.True(trial.Finished);
        Assert.False(trial.Take(prize, null));
        Assert.False(trial.Play(Command.Guard));
        Assert.Equal(gold + 14, trial.Hero.Gold);
        Assert.Equal(trial.Hero.Stats().Life, trial.Hero.Health);
    }
}

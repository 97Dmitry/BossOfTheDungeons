using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class BattleReviewTests
{
    [Fact]
    public void PastTurnsUseTheEquipmentAndCharacterFromBeforeTheRewards()
    {
        var source = new Expedition(CharacterClassEnum.Warrior, 0, Strategy.Tactical).Play();
        var copy = Campaign.Start(source.Hero.Name, source.Hero.Class, source.Seed);
        BattleReview? review = null;
        int index = 0;
        bool sawFlask = false;
        foreach (var decision in source.History)
        {
            Assert.True(copy.Play(decision));
            if (decision is Decision.Enter)
            {
                review = new BattleReview(source, copy.Depth);
                Assert.NotSame(source.Hero, review.Hero);
                Assert.Equal(copy.Hero.Level, review.Hero.Level);
                Assert.Equal(copy.Hero.Stats(), review.Hero.Stats());
                Assert.Equal(copy.Hero.Path, review.Hero.Path);
                Assert.Equal(copy.Hero.Links, review.Hero.Links);
                Assert.Equal(copy.Battle!.Life, review.Opening.Life);
                index = 0;
            }
            if (decision is not Decision.Act action) continue;
            var turn = review!.Turns[index++];
            Assert.Equal(action.Command, turn.Command);
            Assert.Equal(copy.LastTurn!.Events, turn.Result.Events);
            Assert.Equal(copy.LastTurn.Next.Life, turn.Result.Next.Life);
            if (copy.Battle == null) Assert.Equal(review.Turns.Count, index);
            if (action.Command.Kind != ActionKind.Flask) continue;
            sawFlask = true;
            Assert.Equal(turn.Before.Round, turn.Result.Next.Round);
        }
        Assert.True(sawFlask);
        Assert.True(review!.Opening.Room.Depth > Dungeon.CampaignDepth);
    }

    [Fact]
    public void ReviewOnlyIncludesActionsThatAlreadyHappened()
    {
        var run = Campaign.Start("Кир", CharacterClassEnum.Mage, 11);
        Assert.Throws<ArgumentOutOfRangeException>(() => new BattleReview(run, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BattleReview(run, 1));
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        var opening = new BattleReview(run, 1);
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        Assert.Empty(opening.Turns);
        var review = new BattleReview(run, 1);
        var turn = Assert.Single(review.Turns);
        var alternative = new Combat(review.Hero, turn.Before, review.Seed).Preview(Command.Attack(SkillId.Basic));
        Assert.NotNull(alternative);
        Assert.NotSame(run.Battle, turn.Result.Next);
        Assert.NotSame(run.Battle!.Enemies[0], turn.Result.Next.Enemies[0]);
        Assert.True(run.Battle.Guarded);
        Assert.Equal(2, run.History.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => new BattleReview(run, 2));
    }
}

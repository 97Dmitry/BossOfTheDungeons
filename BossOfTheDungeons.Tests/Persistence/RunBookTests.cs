using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class RunBookTests
{
    private static RunBook Reload(RunBook book)
    {
        using var buffer = new MemoryStream();
        book.Write(buffer);
        buffer.Position = 0;
        return RunBook.Read(buffer);
    }

    [Fact]
    public void ScoutingAndPreviewRevealNothingAndContinuationUpdatesOneRow()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var room = run.Scout(Route.Shelter);
        var first = RunBook.Empty.Record(run);
        Assert.Empty(first.Knowledge.Enemies);
        Assert.Empty(first.Knowledge.Events);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var combat = new Combat(run.Hero, run.Battle!, run.Seed);
        Assert.NotNull(combat.Preview(Command.Guard));
        var entered = Reload(first.Record(run));
        Assert.True(entered.Knowledge.Enemies.SetEquals(room.Enemies.Select(e => e.Kind)));
        Assert.DoesNotContain(EventKind.Guard, entered.Knowledge.Events);
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        var after = Reload(entered.Record(run));
        Assert.Contains(EventKind.Guard, after.Knowledge.Events);
        Assert.Equal(2, Assert.Single(after.Attempts).Decisions);
        Assert.Same(after, after.Record(run));
        Assert.Same(after, after.Record(run.Restart()));
        Assert.Empty(after.Records);
        Assert.Empty(after.Achievements);
    }

    [Fact]
    public void EqualTimesKeepTheFirstWinnerAndEvictionOnlyRemovesRows()
    {
        var run = ModeReplayTests.Won();
        var repeat = Campaign.Start(run.Hero.Name, run.Hero.Class, run.Seed, run.Rules);
        foreach (var decision in run.History) Assert.True(repeat.Play(decision));
        var book = Reload(RunBook.Empty.Record(run).Record(repeat));
        Assert.Equal([repeat.AttemptId, run.AttemptId], book.Attempts.Select(a => a.Id));
        Assert.Equal(run.AttemptId, Assert.Single(book.Records).Id);
        for (int i = 0; i < RunBook.Limit - 2; i++)
            book = book.Record(Campaign.Start("Лис", CharacterClassEnum.Mage, i));
        Assert.Equal(run.AttemptId, book.Attempts[^1].Id);
        book = Reload(book.Record(Campaign.Start("Лис", CharacterClassEnum.Mage, 55)));
        Assert.Equal(RunBook.Limit, book.Attempts.Length);
        Assert.Equal(repeat.AttemptId, book.Attempts[^1].Id);
        Assert.Equal(run.AttemptId, Assert.Single(book.Records).Id);
        Assert.Equal(Achievement.NoFlask, Assert.Single(book.Achievements));
        Assert.True(book.Knowledge.Enemies.SetEquals(run.Encountered));
        Assert.True(book.Knowledge.Skills.SetEquals(run.Hero.Trophies));
        Assert.True(book.Knowledge.Items.SetEquals(run.Collected));
    }

    [Fact]
    public void FasterTimesReplaceOnlyTheMatchingRecord()
    {
        var run = ModeReplayTests.Won();
        var first = Assert.Single(RunBook.Empty.Record(run).Records);
        var slower = first with { Id = Guid.NewGuid(), Ticks = first.Ticks + 1 };
        var other = slower with { Group = first.Group with { Start = first.Group.Start with { Seed = 1 } } };
        var book = RunBook.Empty with { Records = [slower, other] };
        var updated = book.Record(run);
        Assert.Equal(2, updated.Records.Length);
        Assert.Contains(other, updated.Records);
        Assert.Equal(run.ElapsedTicks, updated.Records.Single(r => r.Id == run.AttemptId).Ticks);
        Assert.NotEqual(first.Group, first.Group with { Start = first.Group.Start with { Class = CharacterClassEnum.Mage } });
    }

    [Fact]
    public void AnEvacuationAndALossCountTowardsExactlyOneCircle()
    {
        var run = AtlasCheckpoint.OpenTactical();
        int start = run.ElapsedTicks;
        Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.Guides)));
        Assert.True(run.Play(new Decision.Venture(District.Foundry, true, new AtlasRoute(Direct: true))));
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Extract()));
        Assert.True(run.Play(new Decision.Venture(District.Foundry, true)));
        AtlasCheckpoint.Lose(run);
        var book = RunBook.Empty.Record(run);
        Assert.Empty(book.Records);
        Assert.Empty(book.Achievements);
        Assert.Equal(run.ElapsedTicks - start, run.Atlas!.CircleTurns);
        foreach (var district in Enum.GetValues<District>()) AtlasCheckpoint.Conquer(run, district);
        book = Reload(book.Record(run));
        var record = Assert.Single(book.Records);
        Assert.Equal(run.ElapsedTicks - start, record.Ticks);
        Assert.Equal((1, Stake.Mixed, true), (record.Group.Rank, record.Group.Stake, record.Group.Direct));
        Assert.Equal(AtlasTalent.Guides, Assert.Single(record.Talents));
        Assert.Equal(Achievement.Crown, Assert.Single(book.Achievements));
        Assert.Equal(0, run.Atlas.CircleTurns);
        Assert.True(run.Play(new Decision.Venture(District.Gardens, false)));
        Assert.Equal(record.Ticks, Assert.Single(book.Record(run).Records).Ticks);
    }

    [Theory]
    [InlineData(45143, District.Foundry, SkillId.EmberWard)]
    [InlineData(45081, District.Gardens, SkillId.DistillVenom)]
    public void CargoPagesAreDiscoveredOnlyOnReturn(int seed, District district, SkillId page)
    {
        var run = AtlasCheckpoint.OpenWithoutUniquesTactical(seed);
        Assert.True(run.Play(new Decision.Venture(district, false)));
        AtlasCheckpoint.Finish(run);
        Assert.Contains(page, run.Atlas!.Cargo.Trophies);
        var book = RunBook.Empty.Record(run);
        Assert.DoesNotContain(page, book.Knowledge.Skills);
        var evacuated = run.Restart();
        foreach (var decision in run.History) Assert.True(evacuated.Play(decision));
        Assert.True(evacuated.Play(new Decision.Extract()));
        Assert.Contains(page, book.Record(evacuated).Knowledge.Skills);
        Assert.True(run.Play(new Decision.Venture(district, true)));
        AtlasCheckpoint.Lose(run);
        Assert.DoesNotContain(page, book.Record(run).Knowledge.Skills);
    }
}

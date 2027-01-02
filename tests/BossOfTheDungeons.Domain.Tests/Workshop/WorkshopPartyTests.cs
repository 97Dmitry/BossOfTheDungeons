using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class WorkshopPartyTests
{
    private static readonly PartyMember[] Members =
        [new("Ива", CharacterClassEnum.Warrior), new("Лис", CharacterClassEnum.Mage)];

    private static WorkshopStage Entrance()
    {
        WorkshopStage cellar = new("mine", "Шахта", "В глубине грохот.",
            new(9, [Hazard.Vitality], [new(EnemyKind.Bear, 1, 1)]),
            [new("end", "Мост", "К свету.", "M", new(4, 0, 3, 0, []), null,
                new("Обломки", "В камне застряли монеты.", "*"))],
            new("Медведь", "На крепях следы когтей.", "M"), 0);
        return new("fork", "Вход", "Один ключ.", new(1, [], [new(EnemyKind.Guard, 1, 1)]),
            [new("down", "Лестница", "Вниз.", ">", new(7, 48, 0, 100, []), cellar,
                new("Привал", "В нише есть вода.", "+")),
                new("leave", "Дверь", "Наверх.", "^", new(8, 0, 0, 0, []), null,
                    new("Кошель", "У двери рассыпаны медяки.", "$"))],
            new("Караул", "Страж не пускает в шахту.", "!"), 0);
    }

    private static void Win(PartyCampaign run)
    {
        int seat = run.Battle!.ActiveSeat!.Value;
        Assert.True(run.Play(seat, new PartyDecision.Act(seat, Command.Attack(SkillId.Basic))));
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.True(run.LastBattle!.Won);
        Assert.Null(run.Battle);
    }

    [Fact]
    public void TheLastVoteCommitsOneExitAndReplayRestoresTheNextOpening()
    {
        var start = Entrance();
        var run = PartyCampaign.Start(Members, 37, entry: start);
        var down = new PartyDecision.Passage(0, "fork", "down");
        int[] gold = [.. run.Heroes.Select(h => h.Gold)];
        Assert.False(run.Play(0, down));
        Win(run);
        Assert.All(run.LastRewards, reward => Assert.Null(reward));
        Assert.False(run.Play(1, down with { Seat = 1 }));
        Assert.False(run.Play(0, down with { HallId = "mine" }));
        Assert.False(run.Play(0, down with { ExitId = "tampered" }));
        Assert.False(run.Play(0, new PartyDecision.Propose(0, new Decision.Extract())));
        Assert.True(run.Play(0, down));
        int vote = run.Pending!.Number;
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.False(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.Equal(gold, run.Heroes.Select(h => h.Gold));
        Assert.Null(run.LastRewardInfo);
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, vote)));
        Assert.Equal("mine", run.CurrentHall!.Id);
        Assert.Equal("Привал", run.LastRewardInfo!.Name);
        Assert.Equal("Медведь", run.CurrentHall.EncounterInfo.Name);
        Assert.Equal(9, run.DisplayDepth);
        Assert.Equal(EnemyKind.Bear, Assert.Single(run.Battle!.Enemies).Kind);
        Assert.Equal(gold.Select(x => x + 7), run.Heroes.Select(h => h.Gold));
        Assert.All(run.Heroes, h => Assert.Equal(2, h.Level));
        Assert.Equal(1, run.Cleared);
        Win(run);
        Assert.False(run.Play(0, down));
        Assert.True(run.Play(0, new PartyDecision.Passage(0, "mine", "end")));
        vote = run.Pending!.Number;
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, vote)));
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.Equal(CampaignState.Victory, run.State);
        Assert.Equal("Обломки", run.LastRewardInfo!.Name);
        Assert.Equal(2, run.Cleared);
        Assert.False(run.Play(0, new PartyDecision.Passage(0, "mine", "end")));
        Assert.Equal(gold.Select(x => x + 11), run.Heroes.Select(h => h.Gold));
        var replay = PartyCampaign.Start(run.Roster, run.Seed, run.AttemptId, start);
        foreach (var decision in run.History) Assert.True(replay.Play(decision.Seat, decision));
        Assert.Equal(run.State, replay.State);
        Assert.Equal(run.LastRewardInfo, replay.LastRewardInfo);
        Assert.Equal(run.Heroes.Select(h => (h.Health, h.Gold, h.Shards)),
            replay.Heroes.Select(h => (h.Health, h.Gold, h.Shards)));
        Assert.Equal(run.LastBattle!.Events, replay.LastBattle!.Events);
        Assert.NotSame(run.LastBattle.Enemies[0], replay.LastBattle.Enemies[0]);
    }

    [Fact]
    public void ThePartyPaysOnceAndEverySurvivorKeepsTheEffectAfterReplay()
    {
        var start = Entrance();
        var lesson = new WorkshopTalent("mail", 63, "Броня", "Заплата", Talent.Plates, 2, [], []);
        var passage = start.Exits[0] with { Talent = lesson };
        start = start with { Budget = 3, Exits = [passage] };
        var run = PartyCampaign.Start(Members, 37, entry: start);
        Win(run);
        Assert.True(run.Play(0, new PartyDecision.Passage(0, "fork", "down")));
        int vote = run.Pending!.Number;
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.All(run.Heroes, h => Assert.False(h.Has(Talent.Plates)));
        Assert.Equal(3, run.WorkshopProgress.Remaining);
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, vote)));

        var replay = PartyCampaign.Start(run.Roster, run.Seed, run.AttemptId, start);
        foreach (var decision in run.History) Assert.True(replay.Play(decision.Seat, decision));
        Assert.Equal(run.WorkshopProgress, replay.WorkshopProgress);
        Assert.Equal(1, replay.WorkshopProgress.Remaining);
        Assert.NotNull(replay.WorkshopProgress.Blocked(lesson));
        Assert.All(run.Heroes.Concat(replay.Heroes), h =>
        {
            Assert.True(h.Has(Talent.Plates));
            Assert.Equal(1, h.Points);
            Assert.Equal(2, h.Level);
        });
    }

    [Fact]
    public void ARegularCampaignCannotUseWorkshopExits()
    {
        var run = PartyCampaign.Start(Members, 37);
        Assert.False(run.Play(0, new PartyDecision.Passage(0, "fork", "down")));
        Assert.Empty(run.History);
        Assert.Null(run.Pending);
    }
}

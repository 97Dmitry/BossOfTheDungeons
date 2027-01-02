using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Application.Rooms;

// This in-memory log cannot be passed to the save store, the chronicle or
// a host transfer. It holds the immutable, validated pack used for admission.
internal sealed class WorkshopPartyJournal
{
    private readonly List<NetworkCommit> _commits = [];
    public IReadOnlyList<NetworkCommit> Commits => _commits;
    public WorkshopStage Entry { get; }
    public string Name { get; }
    public ModStamp Mod { get; }

    public WorkshopPartyJournal(HallPack pack)
    {
        Mod = ModStamp.From(pack);
        Name = pack.Name;
        // The compiler has checked reachability and excluded cycles. Intern
        // merged branches once, including in graphs with exponentially many paths.
        Dictionary<string, WorkshopStage> stages = [];
        WorkshopStage Compile(Hall hall)
        {
            if (stages.TryGetValue(hall.Id, out var existing)) return existing;
            var stage = new WorkshopStage(hall.Id, hall.Name, hall.Description,
                new(hall.Depth, hall.Hazards, hall.Enemies),
                [.. hall.Exits.Select(e => new WorkshopExit(e.Id, e.Name, e.Description, e.Symbol,
                    e.Reward, e.Target == null ? null : Compile(pack.Find(e.Target)), e.RewardInfo, e.Talent))], hall.EncounterInfo, pack.Budget);
            stages.Add(hall.Id, stage);
            return stage;
        }
        Entry = Compile(pack.Start);
    }

    public void Append(NetworkCommit commit) => _commits.Add(commit);

    public PartyCampaign Restore(PartyCampaign source)
    {
        var replay = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId, Entry);
        foreach (var commit in _commits)
            foreach (var decision in commit.Decisions)
                if (!replay.Play(decision.Seat, decision))
                    throw new InvalidDataException($"Недопустимое решение отряда в мастерской №{replay.History.Count + 1}.");
        return replay;
    }
}

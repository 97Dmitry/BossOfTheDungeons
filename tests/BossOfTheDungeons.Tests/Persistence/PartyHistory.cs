using System.Text.Json;
using BossOfTheDungeons.Contracts.Replays;

namespace BossOfTheDungeons.Tests.Persistence;

internal static class PartyHistory
{
    // Domain tests also replay refusals and votes in progress. Neither belongs in a host checkpoint.
    internal static PartyCampaign Replay(PartyCampaign run)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(run.History, DecisionCodec.Options);
        var decisions = JsonSerializer.Deserialize<PartyDecision[]>(data, DecisionCodec.Options)!;
        var copy = PartyCampaign.Start(run.Roster, run.Seed, run.AttemptId);
        foreach (var decision in decisions) Assert.True(copy.Play(decision.Seat, decision));
        Assert.Equal(run.History, copy.History);
        return copy;
    }

    internal static PartyCampaign Reload(PartyCampaign run)
    {
        using var file = new SaveFile();
        file.Store.CreateNetwork(Journal(run));
        return file.Store.ReadNetwork()!.Restore();
    }

    internal static NetworkJournal Journal(PartyCampaign run)
    {
        var copy = PartyCampaign.Start(run.Roster, run.Seed, run.AttemptId);
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, copy);
        var batch = new List<PartyDecision>();
        foreach (var decision in run.History)
        {
            if (copy.Pending != null && decision is not PartyDecision.Confirm)
                throw new InvalidDataException("В журнал хоста нельзя записать отменённое голосование.");
            Assert.True(copy.Play(decision.Seat, decision));
            batch.Add(decision);
            if (copy.Pending != null) continue;

            // Rebuilding a longer history must preserve every request ID already stored in SQLite.
            var request = Guid.ParseExact($"{copy.History.Count:x32}", "N");
            string action = decision switch
            {
                PartyDecision.Confirm vote => $"yes-{vote.Proposal:x32}",
                PartyDecision.Act => "act",
                _ => "personal"
            };
            journal = journal.Append(new(decision.Seat, request, action, [.. batch]));
            batch.Clear();
        }
        if (copy.Pending != null)
            throw new InvalidDataException("Участники ещё не подтвердили решение отряда.");
        return journal;
    }
}

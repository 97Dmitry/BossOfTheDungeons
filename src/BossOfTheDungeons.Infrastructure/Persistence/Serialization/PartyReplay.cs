using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;

namespace BossOfTheDungeons.Infrastructure.Persistence.Serialization;

// A party has a fixed roster. It cannot be made by importing a single-player journal.
internal sealed record PartyReplay(int Version, int Revision, Guid AttemptId, int Seed,
    PartyMember[] Roster, PartyDecision[] Actions)
{
    internal const int CurrentVersion = RulesEdition.Version;
    internal const int CurrentRevision = RulesEdition.Party;

    public static void Write(Stream output, PartyCampaign run)
    {
        var replay = new PartyReplay(CurrentVersion, CurrentRevision, run.AttemptId, run.Seed,
            [.. run.Roster], [.. run.History]);
        JsonSerializer.Serialize(output, replay, Replay.Options);
    }

    public static PartyCampaign Read(Stream input)
    {
        var party = Replay.ReadDocument(input, Restore);
        party.CancelPending();
        return party;
    }

    internal static PartyCampaign Restore(JsonElement root)
    {
        Replay.CheckHeader(root, CurrentVersion, CurrentRevision);
        Replay.CheckIdentity(root);
        if (!root.TryGetProperty(nameof(Roster), out var roster) || roster.ValueKind != JsonValueKind.Array ||
            roster.GetArrayLength() is < 2 or > 4)
            throw new InvalidDataException("В журнале нужен отряд из 2–4 героев.");
        foreach (var member in roster.EnumerateArray())
            if (member.ValueKind != JsonValueKind.Object || !member.TryGetProperty(nameof(PartyMember.Name), out var name) ||
                name.ValueKind != JsonValueKind.String || !Character.ValidName(name.GetString()!) ||
                !member.TryGetProperty(nameof(PartyMember.Class), out var kind) || kind.ValueKind != JsonValueKind.String ||
                !Enum.TryParse<CharacterClassEnum>(kind.GetString(), out var id) || !Enum.IsDefined(id) || !kind.ValueEquals(id.ToString()))
                throw new InvalidDataException("Неверное имя или класс участника отряда.");
        if (!root.TryGetProperty(nameof(Actions), out var actions) || actions.ValueKind != JsonValueKind.Array ||
            actions.GetArrayLength() > Campaign.DecisionLimit)
            throw new InvalidDataException("Неверная история отряда.");

        return root.Deserialize<PartyReplay>(Replay.Options)!.Restore();
    }

    internal PartyCampaign Restore()
    {
        var party = PartyCampaign.Start(Roster, Seed, AttemptId);
        foreach (var decision in Actions)
            if (decision == null || !party.Play(decision.Seat, decision))
                throw new InvalidDataException($"Недопустимое решение отряда №{party.History.Count + 1}.");
        return party;
    }
}

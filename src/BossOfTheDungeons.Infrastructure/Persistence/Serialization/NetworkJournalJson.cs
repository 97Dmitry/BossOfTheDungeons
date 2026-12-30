using System.Security.Cryptography;
using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;

namespace BossOfTheDungeons.Infrastructure.Persistence.Serialization;

public sealed class NetworkJournalJson : IJournalFormat
{
    public static NetworkJournalJson Instance { get; } = new();
    private NetworkJournalJson() { }

    internal const int CurrentVersion = 2;

    // Version and Revision identify the rules for replay. CommittedRevision
    // instead counts durable requests, independently of the wire protocol.
    private sealed record Document(int NetworkVersion, int Version, int Revision, Guid AttemptId,
        int Seed, PartyMember[] Roster, int Generation, int HostSeat, HostStatus Status, TransferStamp? Transfer,
        int CommittedRevision, NetworkCommit[] Commits, string Digest);

    private static string Checksum<T>(T value) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Replay.Options)));

    private static Document Snapshot(NetworkJournal journal) => new(CurrentVersion, PartyReplay.CurrentVersion,
        PartyReplay.CurrentRevision, journal.AttemptId, journal.Seed, [.. journal.Roster], journal.Generation,
        journal.HostSeat, journal.Status, journal.Transfer, journal.Revision, [.. journal.Commits], "");

    // A persisted journal must also fit in the transfer envelope. The empty
    // checksum field is replaced by precisely 64 ASCII hex characters.
    internal static (string Digest, long Bytes) Measure(NetworkJournal journal)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(Snapshot(journal), Replay.Options);
        return (Convert.ToHexString(SHA256.HashData(data)), data.Length + 64L);
    }

    // Recovery may need the digest of a candidate rejected by the storage limit.
    public string Digest(NetworkJournal journal) => Measure(journal).Digest;

    public string TransferDigest(NetworkJournal journal, TransferStamp stamp, PartyCampaign boundary) => Checksum(new
    {
        Version = PartyReplay.CurrentVersion,
        Revision = PartyReplay.CurrentRevision,
        Stamp = stamp with { Digest = "" },
        journal.Seed,
        journal.Roster,
        Commits = journal.Commits.Take(stamp.Revision),
        State = TransferBoundary.Digest(boundary)
    });

    internal static void Write(Stream output, NetworkJournal journal)
    {
        var document = Snapshot(journal);
        JsonSerializer.Serialize(output, document with { Digest = Checksum(document) }, Replay.Options);
    }

    public byte[] Encode(NetworkJournal journal)
    {
        using var buffer = new MemoryStream();
        Write(buffer, journal);
        return buffer.ToArray();
    }

    public NetworkJournal Decode(byte[] bytes)
    {
        using var input = new MemoryStream(bytes, writable: false);
        return Read(input);
    }

    public static NetworkJournal Read(Stream input) => Replay.ReadDocument(input, root =>
    {
        var journal = Parse(root);
        journal.Restore();
        return journal;
    });

    internal static NetworkJournal Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(Document.NetworkVersion), out var marker) ||
            marker.ValueKind != JsonValueKind.Number || !marker.TryGetInt32(out int version) || version != CurrentVersion)
            throw new InvalidDataException("Нужен отдельный сетевой журнал поддерживаемой версии.");
        Replay.CheckHeader(root, PartyReplay.CurrentVersion, PartyReplay.CurrentRevision);
        Replay.CheckIdentity(root);
        if (!root.TryGetProperty(nameof(Document.Roster), out var roster) || roster.ValueKind != JsonValueKind.Array ||
            roster.GetArrayLength() is < 2 or > 4)
            throw new InvalidDataException("В журнале нужен отряд из 2–4 героев.");
        if (!root.TryGetProperty(nameof(Document.Commits), out var commits) || commits.ValueKind != JsonValueKind.Array ||
            commits.GetArrayLength() > Campaign.DecisionLimit)
            throw new InvalidDataException("Неверная история сетевых запросов.");

        var document = root.Deserialize<Document>(Replay.Options)!;
        if (document.Commits.Any(commit => commit == null || commit.Decisions.IsDefault) ||
            document.Generation < 1 || document.CommittedRevision != document.Commits.Length ||
            !root.GetProperty(nameof(Document.Status)).ValueEquals(document.Status.ToString()))
            throw new InvalidDataException("Неверный статус, поколение или ревизия сетевого журнала.");
        for (int i = 0; i < document.Roster.Length; i++)
        {
            var member = document.Roster[i];
            if (member == null || !Character.ValidName(member.Name) || !Enum.IsDefined(member.Class) ||
                !roster[i].GetProperty(nameof(PartyMember.Class)).ValueEquals(member.Class.ToString()))
                throw new InvalidDataException("Неверное имя или класс участника отряда.");
        }
        return NetworkJournal.Rehydrate(Instance, document.AttemptId, document.Seed, document.Roster, document.Generation,
            document.HostSeat, document.Status, document.Transfer, document.Commits, document.Digest);
    }
}

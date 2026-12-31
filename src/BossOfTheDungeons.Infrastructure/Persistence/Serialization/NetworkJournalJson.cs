using System.Security.Cryptography;
using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Contracts.Replays;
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
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, DecisionCodec.Options)));

    private static Document Snapshot(NetworkJournal journal) => new(CurrentVersion, RulesEdition.Version,
        RulesEdition.Party, journal.AttemptId, journal.Seed, [.. journal.Roster], journal.Generation,
        journal.HostSeat, journal.Status, journal.Transfer, journal.Revision, [.. journal.Commits], "");

    // A persisted journal must also fit in the transfer envelope. The empty
    // checksum field is replaced by precisely 64 ASCII hex characters.
    internal static (string Digest, long Bytes) Measure(NetworkJournal journal)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(Snapshot(journal), DecisionCodec.Options);
        return (Convert.ToHexString(SHA256.HashData(data)), data.Length + 64L);
    }

    // Recovery may need the digest of a candidate rejected by the storage limit.
    public string Digest(NetworkJournal journal) => Measure(journal).Digest;

    public string TransferDigest(NetworkJournal journal, TransferStamp stamp, PartyCampaign boundary) => Checksum(new
    {
        Version = RulesEdition.Version,
        Revision = RulesEdition.Party,
        Stamp = stamp with { Digest = "" },
        journal.Seed,
        journal.Roster,
        Commits = journal.Commits.Take(stamp.Revision),
        State = TransferBoundary.Digest(boundary)
    });

    public byte[] Encode(NetworkJournal journal)
    {
        var document = Snapshot(journal);
        return JsonSerializer.SerializeToUtf8Bytes(document with { Digest = Checksum(document) }, DecisionCodec.Options);
    }

    public NetworkJournal Decode(byte[] bytes)
    {
        Projection.CheckSize(bytes.Length);
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions
            {
                MaxDepth = DecisionCodec.Options.MaxDepth,
                AllowDuplicateProperties = false
            });
            var journal = Parse(document.RootElement);
            journal.Restore();
            return journal;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Неверный формат сетевого журнала.", error);
        }
    }

    private static NetworkJournal Parse(JsonElement root)
    {
        // Reject another ruleset before interpreting any of its decisions.
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(Document.NetworkVersion), out var marker) ||
            marker.ValueKind != JsonValueKind.Number || !marker.TryGetInt32(out int version) || version != CurrentVersion)
            throw new InvalidDataException("Нужен сетевой журнал текущей версии.");
        if (!root.TryGetProperty(nameof(Document.Version), out var rules) || rules.ValueKind != JsonValueKind.Number ||
            !rules.TryGetInt32(out int format) || format != RulesEdition.Version)
            throw new InvalidDataException($"Версия журнала не подходит. Нужна версия {RulesEdition.Version}.");
        if (!root.TryGetProperty(nameof(Document.Revision), out var edition) || edition.ValueKind != JsonValueKind.Number ||
            !edition.TryGetInt32(out int revision) || revision != RulesEdition.Party)
            throw new InvalidDataException($"Редакция журнала не подходит. Нужна редакция {RulesEdition.Party}.");
        if (!root.TryGetProperty(nameof(Document.AttemptId), out var id) || id.ValueKind != JsonValueKind.String ||
            !id.TryGetGuid(out var attempt) || attempt == Guid.Empty)
            throw new InvalidDataException("Некорректный идентификатор попытки.");
        if (!root.TryGetProperty(nameof(Document.Roster), out var roster) || roster.ValueKind != JsonValueKind.Array ||
            roster.GetArrayLength() is < 2 or > 4)
            throw new InvalidDataException("В журнале нужен отряд из 2–4 героев.");
        if (!root.TryGetProperty(nameof(Document.Commits), out var commits) || commits.ValueKind != JsonValueKind.Array ||
            commits.GetArrayLength() > Campaign.DecisionLimit)
            throw new InvalidDataException("Неверная история сетевых запросов.");

        var document = root.Deserialize<Document>(DecisionCodec.Options)!;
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

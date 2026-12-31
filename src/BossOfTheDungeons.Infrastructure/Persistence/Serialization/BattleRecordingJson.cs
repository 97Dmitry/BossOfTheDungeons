using System.Security.Cryptography;
using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;

namespace BossOfTheDungeons.Infrastructure.Persistence.Serialization;

internal static class BattleRecordingJson
{
    private const int CurrentVersion = 1;
    private static JsonSerializerOptions Options => DecisionCodec.Options;

    // Keep actions untyped until both the envelope and the rules match.
    private sealed record Document(int BattleVersion, int Version, int Revision, int Seed,
        RunMode Mode, ChallengeId Challenge, CharacterClassEnum[] Classes, int Number,
        JsonElement Decisions, string Digest);

    private static string Checksum(Document document) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(document with { Digest = "" }, Options)));

    internal static byte[] Encode(BattleRecording recording)
    {
        Document document;
        if (recording.Solo is { } solo)
        {
            var rules = solo.Hero.Rules;
            document = new(CurrentVersion, RulesEdition.Version, RulesEdition.Solo, solo.Seed,
                rules.Mode, rules.Challenge, [solo.Hero.Class], recording.Number,
                JsonSerializer.SerializeToElement(recording.SoloHistory, Options), "");
        }
        else
        {
            var party = recording.Party!;
            document = new(CurrentVersion, RulesEdition.Version, RulesEdition.Party, party.Seed,
                RunMode.Normal, ChallengeId.None, [.. party.Roster.Select(m => m.Class)], recording.Number,
                JsonSerializer.SerializeToElement(party.History, Options), "");
        }
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document with { Digest = Checksum(document) }, Options);
        Projection.CheckSize(bytes.Length);
        return bytes;
    }

    internal static BattleRecording Decode(byte[] bytes)
    {
        try
        {
            var document = JsonSerializer.Deserialize<Document>(bytes, Options)
                ?? throw new InvalidDataException("Пустая запись боя.");
            if (document.BattleVersion != CurrentVersion || document.Version != RulesEdition.Version ||
                document.Revision != (document.Classes.Length == 1 ? RulesEdition.Solo : RulesEdition.Party))
                throw new InvalidDataException("Нужна запись боя для текущей версии игры.");
            var rules = new RunRules(document.Mode, document.Challenge);
            if (document.Classes.Length is < 1 or > 4 || document.Classes.Any(c => !Enum.IsDefined(c)) ||
                !rules.Valid || document.Classes.Length > 1 && rules != default ||
                document.Decisions.ValueKind != JsonValueKind.Array ||
                document.Decisions.GetArrayLength() is < 1 or > Campaign.DecisionLimit ||
                document.Number < 1 || document.Number > document.Decisions.GetArrayLength())
                throw new InvalidDataException("Проверьте состав отряда, режим и число решений в записи боя.");
            if (document.Digest != Checksum(document))
                throw new InvalidDataException("Запись боя повреждена. Контрольная сумма не совпала.");

            return document.Classes.Length == 1
                ? BattleRecording.ReplaySolo(document.Seed, document.Classes[0], rules, document.Number,
                    document.Decisions.Deserialize<Decision[]>(Options)!)
                : BattleRecording.ReplayParty(document.Seed, document.Classes, document.Number,
                    document.Decisions.Deserialize<PartyDecision[]>(Options)!);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or InvalidOperationException
            or ArgumentException or IndexOutOfRangeException or OverflowException or KeyNotFoundException)
        {
            throw new InvalidDataException("Не удалось прочитать запись боя. Проверьте файл.", error);
        }
    }
}

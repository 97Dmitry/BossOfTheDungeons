using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Application.Journals;

// Only the decisions through this encounter leave the save. Replaying under
// fresh names also removes the original identities from the review itself.
public sealed class BattleRecording
{
    public int Number { get; }
    public bool Complete { get; }
    public BattleReview? Solo { get; }
    public IReadOnlyList<Decision> SoloHistory { get; } = [];
    public PartyCampaign? Party { get; }
    public IReadOnlyList<int> PartyPositions { get; } = [];

    public int PartyPracticeTurns => Party == null ? 0 : PartyPositions.Count - (Complete ? 1 : 0);

    public string PartyPracticePrompt => Party == null
        ? throw new InvalidDataException("Для совместной пробы нужна запись боя отряда.")
        : PartyPracticeTurns == 0 ? throw new InvalidDataException("Отряд погиб до первого хода.")
        : "С какого действия начать? Enter · 1. " +
            (Complete ? $"Последнее действие · {PartyPracticeTurns}." :
                $"Чтобы доиграть бой с места остановки, введите {PartyPracticeTurns}.");

    private BattleRecording(Campaign run)
    {
        Number = run.Encounters.Count;
        Complete = run.Battle == null;
        SoloHistory = run.History;
        Solo = new BattleReview(run, run.Encounters[^1]);
    }

    private BattleRecording(PartyCampaign party, int number, List<int> positions)
    {
        Number = number;
        Complete = party.Battle == null;
        Party = party;
        PartyPositions = positions.AsReadOnly();
    }

    public static BattleRecording Capture(SavedRun saved, int? number = null)
    {
        if (saved.Solo is { } solo)
        {
            int encounter = Select(number, solo.Encounters.Count);
            int end = solo.Encounters[encounter - 1].Position + 1;
            while (end < solo.History.Count && solo.History[end] is Decision.Act) end++;
            return ReplaySolo(solo.Seed, solo.Hero.Class, solo.Rules, encounter, solo.History.Take(end));
        }

        var party = saved.Party!;
        int count = party.History.Count(d => d is PartyDecision.Propose { Action: Decision.Encounter });
        return PlayThrough(party.Seed, party.Roster.Select(m => m.Class), Select(number, count), party.History);
    }

    private static int Select(int? number, int count)
    {
        if (count == 0) throw new InvalidDataException("В этом походе ещё не было боёв.");
        if (number < 1 || number > count)
            throw new InvalidDataException(count == 1
                ? "В походе был только один бой. Укажите номер 1."
                : $"Укажите номер боя от 1 до {count}.");
        return number ?? count;
    }

    public static BattleRecording ReplaySolo(int seed, CharacterClassEnum hero, RunRules rules, int number,
        IEnumerable<Decision> decisions)
    {
        var run = Campaign.Start("Герой", hero, seed, rules);
        foreach (var decision in decisions)
        {
            if (run.Encounters.Count == number && run.Battle == null)
                throw new InvalidDataException("После боя в записи есть лишние решения.");
            if (decision == null || !run.Play(decision))
                throw new InvalidDataException($"Не удалось повторить решение №{run.History.Count + 1}.");
        }
        if (number < 1 || run.Encounters.Count != number)
            throw new InvalidDataException("В записи нет указанного боя.");
        return new BattleRecording(run);
    }

    public static BattleRecording ReplayParty(int seed, IEnumerable<CharacterClassEnum> classes, int number,
        IReadOnlyList<PartyDecision> decisions)
    {
        var recording = PlayThrough(seed, classes, number, decisions);
        if (recording.Party!.History.Count != decisions.Count)
            throw new InvalidDataException("После боя в записи есть лишние решения.");
        return recording;
    }

    private static BattleRecording PlayThrough(int seed, IEnumerable<CharacterClassEnum> classes, int number,
        IReadOnlyList<PartyDecision> decisions)
    {
        var party = PartyCampaign.Start([.. classes.Select((hero, seat) => new PartyMember($"Герой {seat + 1}", hero))], seed);
        var positions = new List<int>();
        int encounter = 0;
        foreach (var decision in decisions)
        {
            bool beforeEntrance = party.Battle == null;
            if (decision is null or PartyDecision.Decline ||
                party.Pending != null && decision is not PartyDecision.Confirm ||
                !party.Play(decision.Seat, decision))
                throw new InvalidDataException($"Не удалось повторить решение отряда №{party.History.Count + 1}.");

            // Only the last vote resolves a joint order. An ambush can also
            // end the fight on that very vote, before anyone gets a turn.
            if (!party.ResolvedCombat) continue;
            if (beforeEntrance) encounter++;
            if (encounter != number) continue;
            positions.Add(party.History.Count - 1);
            if (party.Battle == null) break;
        }

        if (party.Pending != null) throw new InvalidDataException("В записи не хватает голосов отряда.");
        if (positions.Count == 0) throw new InvalidDataException("В записи нет указанного боя.");
        return new BattleRecording(party, number, positions);
    }
}

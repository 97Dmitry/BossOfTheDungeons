namespace BossOfTheDungeons.Application.Journals;

public sealed class PartyPractice
{
    private readonly int _start;
    public PartyCampaign Run { get; private set; }
    public PartyCampaign Original { get; }
    public int Count { get; private set; }
    public bool Finished => Run.Battle == null;

    internal PartyPractice(PartyCampaign original, int start)
    {
        Original = original;
        _start = start;
        Run = new PartyReviewCursor(original).Through(start);
    }

    public bool Play(int seat, PartyDecision decision)
    {
        if (Finished || decision is not (PartyDecision.Act or PartyDecision.Brace or
            PartyDecision.Revive { Item: Rescue.Spark } or PartyDecision.Confirm or PartyDecision.Decline))
            return false;
        if (!Run.Play(seat, decision)) return false;
        if (decision is PartyDecision.Decline declined)
        {
            // A rejected offer, like a rejected room vote, uses no journal space.
            Run = new PartyReviewCursor(Run).Through(declined.Proposal - 1);
        }
        else if (Run.ResolvedCombat) Count++;
        return true;
    }

    public bool Undo()
    {
        if (Count == 0 && Run.Pending == null) return false;
        int start = Run.Pending != null ? Run.Pending.Number - 1 :
            Run.History[^1] is PartyDecision.Confirm reply ? reply.Proposal - 1 : Run.History.Count - 1;
        if (Run.Pending == null) Count--;
        Run = new PartyReviewCursor(Run).Through(start);
        return true;
    }

    public void Retry()
    {
        Run = new PartyReviewCursor(Original).Through(_start);
        Count = 0;
    }

    public string[] Comparison()
    {
        var lines = new List<string>();
        Describe("Запись", Original, lines);
        Describe("Проба", Run, lines);
        return [.. lines];
    }

    private static void Describe(string label, PartyCampaign party, List<string> lines)
    {
        // A victory already granted loot and a return restored spent sparks.
        // Count uses during this encounter and read health at the last blow.
        var battle = party.Battle ?? party.LastBattle!;
        var sparks = new int[party.Heroes.Count];
        int confirmed = party.Pending?.Number - 1 ?? party.History.Count;
        for (int i = confirmed - 1; i >= 0; i--)
        {
            var order = party.History[i];
            if (order is PartyDecision.Propose { Action: Decision.Encounter }) break;
            if (order is PartyDecision.Revive { Item: Rescue.Spark }) sparks[order.Seat]++;
        }

        string Name(int seat)
        {
            string name = party.Heroes[seat].Name;
            return party.Heroes.Count(hero => hero.Name == name) > 1 ? $"{seat + 1} · {name}" : name;
        }

        string outcome = party.LastReturned ? "Молитва о возврате" :
            battle.Won ? "Победа" : battle.Over ? "Отряд погиб" :
            $"Бой не завершён · Ход · {Name(battle.ActiveSeat!.Value)}";
        lines.Add($"{label} · {outcome} · Такт {battle.Round} · Жизнь врагов {battle.Enemies.Sum(e => e.Health)}");
        for (int i = 0; i < party.Heroes.Count; i++)
        {
            var member = battle.Members[i];
            string life = member.Life > 0 ? $"Жизнь {member.Life}" : member.Raised ? "Пал после воскрешения" : "Пал";
            string raised = member.Raised && member.Life > 0 ? " · Воскрешён" : "";
            string refund = party.LastReturned && sparks[i] > 0 ? $" · Возвращено {sparks[i]}" : "";
            lines.Add($"{Name(i)} · {life} · Барьер {member.Barrier} · Мана {member.Mana} · " +
                $"Заряд {member.Charge} · Фляга {member.Flasks} · Потрачено искр {sparks[i]}{refund}{raised}");
        }
    }
}

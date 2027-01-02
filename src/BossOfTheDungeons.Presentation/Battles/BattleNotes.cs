namespace BossOfTheDungeons.Presentation.Battles;

// Only settled events enter the strip. A forecast may be replaced as often as
// the player moves the cursor, without altering the strip or starting a timer.
internal static class BattleNotes
{
    private enum Priority { Fallen, Phase, Death, Interrupt, Discharge, Path, Route, Block, Fire, Hit }
    private readonly record struct Note(Priority Priority, string Text, Tone Color, string? Compact = null);

    public static Line? Solo(Battle battle, PlayedTurn? turn)
    {
        if (turn == null && (battle.HeroActions != 0 || battle.Drank)) return null;
        var events = turn?.Result.Events ?? battle.OpeningEvents;
        // The solo result already reports the attack, guard and net life/barrier deltas.
        return Summary(events.Select(e => e.Kind switch
        {
            EventKind.PathEffect => new Note(Priority.Path, PathEffectText.Describe(e.Source, e.Amount, e.Status), Tone.Teal),
            EventKind.Discharge when e.Status is { } spent =>
                Spent(e.Subject, spent, e.Amount, e.Remaining,
                    events.Count(hit => hit.Kind == EventKind.Strike && hit.Skill == e.Skill && hit.Subject == e.Subject)),
            _ => Describe(e.Kind, e.Status, e.Subject >= 0 ? battle.Enemies[e.Subject].Name : null, "Вы")
        }), HitReport.Solo(battle, events));
    }

    public static Line? Party(RoomBattle battle)
    {
        Note? Read(RoomEvent e)
        {
            if ((uint)e.Seat >= battle.Heroes.Length) return null;
            var member = battle.Heroes[e.Seat];
            string hero = $"Герой {e.Seat + 1}";
            if (member.Life == 0 && e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage or EventKind.Wave or EventKind.Collapse)
                return new(Priority.Fallen, $"× {hero} пал", Tone.Red);
            string? foe = (uint)e.Subject < battle.Enemies.Length ? battle.Enemies[e.Subject].Name : null;
            return e.Kind switch
            {
                EventKind.EnemyStrike when foe != null => new(Priority.Hit, $"Удар · {foe} → {hero} · {e.Amount}", Tone.Red),
                EventKind.Strike when foe != null => new(Priority.Hit, $"Удар · {foe} −{e.Amount}", Tone.Teal),
                EventKind.Discharge when foe != null && e.Status is Status.Burn or Status.Bleed or Status.Poison =>
                    Spent(e.Subject, e.Status.Value, e.Amount, e.Remaining,
                        battle.Events.Count(hit => hit.Kind == EventKind.Strike && hit.Skill == e.Skill && hit.Subject == e.Subject),
                        $"Г{e.Seat + 1}"),
                EventKind.Guard => new(Priority.Block, $"Защита · {hero}", Tone.Blue),
                EventKind.PathEffect when e.ProtectedSeat is int ally => new(Priority.Path,
                    $"Г{e.Seat + 1} прикрывает Г{ally + 1} · {PathEffectText.Describe(e.Source, e.Amount, e.Status)}", Tone.Teal),
                EventKind.PathEffect => new(Priority.Path,
                    $"Г{e.Seat + 1} · {PathEffectText.Describe(e.Source, e.Amount, e.Status)}", Tone.Teal),
                EventKind.Braced => new(Priority.Block, $"Щит к щиту · Г{e.Seat + 1} и Г{e.Subject + 1} · по {e.Amount} маны", Tone.Teal),
                _ => Describe(e.Kind, e.Status, foe, hero)
            };
        }
        return Summary(battle.Events.Select(Read), HitReport.Party(battle));
    }

    private static Note Spent(int index, Status status, int damage, int remaining, int hits, string hero = "")
    {
        string target = $"{hero}→В{index + 1}" + (hits > 0 ? $"×{hits}" : "");
        return new(Priority.Discharge, $"{target} · {WoundSpending.Brief(status, damage, remaining)}", Tone.Ember);
    }

    private static Note? Describe(EventKind kind, Status? status, string? foe, string hero)
    {
        if (kind == EventKind.Wound && status == Status.Burn)
            return new(Priority.Fire, $"[П] Поджог · {hero}", Tone.Ember);
        if (foe == null) return null;
        return kind switch
        {
            EventKind.Enrage => new(Priority.Phase, $"! {foe} → фаза II", Tone.Gold),
            EventKind.ThirdPhase => new(Priority.Phase, $"! {foe} → фаза III", Tone.Gold),
            EventKind.Death => new(Priority.Death, $"× Побеждён враг · {foe}", Tone.Green),
            EventKind.Interrupted => new(Priority.Interrupt, $"× Срыв · {foe}", Tone.Teal),
            EventKind.MissedInterrupt => new(Priority.Interrupt, $"Метка исчезла · {foe}", Tone.Dim),
            EventKind.EnemyBlocked => new(Priority.Block, $"Блок · {foe}", Tone.Blue),
            EventKind.Afflicted when status == Status.Burn => new(Priority.Fire, $"[П] Поджог · {foe}", Tone.Ember),
            _ => null
        };
    }

    private static Line? Summary(IEnumerable<Note?> events, IEnumerable<Line> routes)
    {
        // Leave the full chronology, including repeated hits, in the journal.
        var notes = events.Where(n => n.HasValue).Select(n => n!.Value)
            .Concat(routes.Select(r => new Note(Priority.Route, r.Text, r.Color, r.Compact)))
            .Distinct().OrderBy(n => n.Priority).Take(3).ToArray();
        if (notes.Length == 0) return null;
        return new(string.Join("   /   ", notes.Select(n => n.Text)), notes[0].Color,
            notes[0].Compact ?? notes[0].Text, Center: true);
    }
}

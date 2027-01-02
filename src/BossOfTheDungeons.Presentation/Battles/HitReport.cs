namespace BossOfTheDungeons.Presentation.Battles;

// Each cast visits a target once, but its series can end early. Only strikes
// count towards the route. A discharge, tick or death blast is not another hit.
internal static class HitReport
{
    public static IEnumerable<Line> Solo(Battle after, IReadOnlyList<BattleEvent> events) =>
        Describe(events.Where(e => e.Kind == EventKind.Strike).Select(e => (e.Skill, e.Subject, e.Owner)),
            (i, status) => WoundSpending.Remaining(after.Enemies[i], status));

    public static IEnumerable<Line> Party(PartyBattle after, IReadOnlyList<PartyEvent> events) =>
        Describe(events.Where(e => e.Event.Kind == EventKind.Strike).Select(e => (e.Event.Skill, e.Event.Subject, (int?)e.Seat)),
            (i, status) => WoundSpending.Remaining(after.Enemies[i], status));

    public static IEnumerable<Line> Party(RoomBattle after) =>
        Describe(after.Events.Where(e => e.Kind == EventKind.Strike && (uint)e.Subject < after.Enemies.Length &&
            (uint)e.Seat < after.Heroes.Length).Select(e => (e.Skill, e.Subject, (int?)e.Seat)),
            (i, status) => WoundSpending.Remaining(after.Enemies[i], status));

    private static IEnumerable<Line> Describe(IEnumerable<(SkillId Skill, int Subject, int? Seat)> hits,
        Func<int, Status, int> remaining)
    {
        foreach (var cast in hits.GroupBy(hit => (hit.Skill, hit.Seat)))
        {
            var (id, seat) = cast.Key;
            if (id is not (SkillId.FireBall or SkillId.SteelStrike or SkillId.DoubleStrike)) continue;
            var skill = Skill.Get(id);
            if (skill.Effect is not { } wound) continue;
            var targets = cast.GroupBy(hit => hit.Subject)
                .Select(g => (Number: g.Key + 1, Hits: g.Count(), Left: remaining(g.Key, wound))).ToArray();
            string who = seat == null ? "" : $"Г{seat + 1} · ";
            string route = string.Join(" → ", targets.Select(t => $"Враг {t.Number} ×{t.Hits}"));
            string balance = string.Join(" · ", targets.Select(t => $"В{t.Number} {WoundSpending.Balance(wound, t.Left)}"));
            string compact = string.Join("→", targets.Select(t => $"В{t.Number}×{t.Hits}"));
            string left = Amounts(wound, targets.Select(t => t.Left));
            // Kindling and Venom can replace the original wound. Keep its zero
            // visible alongside what can still be spent on the next action.
            foreach (var other in new[] { Status.Burn, Status.Poison })
            {
                if (other == wound || !targets.Any(t => t.Left == 0 && remaining(t.Number - 1, other) > 0)) continue;
                foreach (var t in targets)
                    if (remaining(t.Number - 1, other) is > 0 and var n)
                        balance += $" · В{t.Number} {WoundSpending.Balance(other, n)}";
                left += " · " + Amounts(other, targets.Select(t => remaining(t.Number - 1, other)));
            }
            yield return new($"{who}{skill.Name} · попаданий {cast.Count()} → {route} · Осталось · {balance}",
                Tone.Teal, $"{who}{cast.Count()} → {compact} · {left}");
        }
    }

    private static string Amounts(Status wound, IEnumerable<int> values)
    {
        string amounts = string.Join("/", values);
        return wound == Status.Poison ? $"яд ×{amounts}" : $"{Labels.StatusName(wound)} {amounts} т.";
    }
}

namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    // One FIFO for a whole chain, including kills caused by another hero's pyre.
    // The author retains their own stats, resources and per-tick limits.
    private TurnResolver Author(int seat)
    {
        if (seat == state.Seat) return this;
        var author = state.Party!.Resolver(seat);
        author._events = _events;
        author._deaths = _deaths;
        return author;
    }

    private IReadOnlyList<BattleEvent> OwnEvents(IReadOnlyList<BattleEvent> events) =>
        state.Seat == null ? events : [.. events.Where(e => e.Owner == null || e.Owner == state.Seat)];

    // Apply all due damage in application order before spreading any remaining wounds.
    // Round and grant benefits once per author and target, as in single-player.
    internal static void TickPartyEnemies(PartyBattle party)
    {
        var due = new List<(int Target, Effect Wound)>();
        int purifier = -1;
        for (int i = 0; i < party.Enemies.Count; i++)
        {
            var enemy = party.Enemies[i];
            if (!enemy.Alive) continue;
            if (enemy.Catalyst == Catalyst.Purifier && !enemy.Effects.Has(Status.Shock)) purifier = i;
            foreach (var wound in enemy.Effects.Active)
                if (wound.Damaging && wound.NextAt == party.Time) due.Add((i, wound));
        }

        if (due.Count > 0)
        {
            var chain = party.Resolver(0);
            var authors = new TurnResolver?[party.Members.Count];
            var totals = new Dictionary<(int Seat, int Target), (int Raw, int Power, int Dealt)>();
            foreach (var (target, wound) in due.OrderBy(d => d.Wound.Id))
            {
                var enemy = party.Enemies[target];
                if (!enemy.Alive) continue;
                int seat = wound.Owner ?? 0;
                var author = authors[seat] ??= chain.Author(seat);
                var previous = totals.GetValueOrDefault((seat, target));
                int raw = previous.Raw + enemy.Effects.DamagePerTurn(wound, enemy.Defense);
                int power = author.WoundPower(enemy, raw);
                int dealt = author.HurtEnemy(target, power - previous.Power, EventKind.Ailment);
                totals[(seat, target)] = (raw, power, previous.Dealt + dealt);
            }
            foreach (var ((seat, target), total) in totals)
                authors[seat]!.WoundBenefits(party.Enemies[target], total.Dealt);

            // Paid ticks must not compete with transferred doses for a slot. Keep shock
            // and fracture through the last instant, including any resulting blasts.
            foreach (var enemy in party.Enemies)
                if (enemy.Alive) enemy.Effects.Elapse(timed: true, damageOnly: true);
            chain.ResolveDeaths();
            chain.Purge(purifier, true);
            party.Report(0, chain.Events);
        }
        foreach (var enemy in party.Enemies)
            if (enemy.Alive) enemy.Effects.Elapse(timed: true);
    }
}

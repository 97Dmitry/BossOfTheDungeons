namespace BossOfTheDungeons.Domain.Battles;

// Drinking is a free action: no random rolls, enemy moves, elapsed effects or lost riposte.
internal static class FlaskEffect
{
    public static Forecast? Preview(Character hero, HeroStats stats, Battle state, bool copy = true)
    {
        var after = copy ? state.Copy() : state;
        var events = new List<BattleEvent>();
        int power = stats.Life * hero.FlaskPercent / 100;
        bool convert = hero.Has(Talent.Transfusion);
        int life = convert ? 0 : Math.Min(power, stats.Life - state.Life);
        int mana = hero.Wears(Relic.Ink) ? stats.Mana - state.Mana : 0;
        int shield = convert ? power : 0;
        int cleansed = state.Wounds.Active.Count + state.Slows.Active.Count + (state.Provoker == null ? 0 : 1);
        if (cleansed > 0) events.Add(new(EventKind.Cleanse, Amount: cleansed));
        if (mana > 0) events.Add(new(EventKind.Mana, Amount: mana));
        if (hero.Infusion != Infusion.None)
            shield += Infuse(hero.Infusion, after, events);
        int barrier = Math.Clamp(stats.Life * 60 / 100 - state.Barrier, 0, shield);
        if (barrier > 0) events.Add(new(EventKind.Barrier, Amount: barrier));
        if (life == 0 && events.Count == 0) return null;

        after.Flasks--;
        if (after.Flasks == 0) after.DrankLastFlask = true;
        after.Drank = true;
        after.Wounds.Cleanse();
        after.Slows.Cleanse();
        after.Provoker = null;
        after.Mana += mana;
        after.Life += life;
        after.Barrier += barrier;
        events.Insert(0, new(EventKind.Flask, Amount: life));
        return new Forecast(after, events.AsReadOnly());
    }

    // These are direct applications, not hits. They cannot trigger critical or on-hit bonuses.
    private static int Infuse(Infusion infusion, Battle after, List<BattleEvent> events)
    {
        int shield = 0;
        for (int i = 0; i < after.Enemies.Count; i++)
        {
            var enemy = after.Enemies[i];
            if (!enemy.Alive) continue;
            var effects = enemy.Effects;
            switch (infusion)
            {
                case Infusion.Rust:
                    if (effects.Apply(Status.Fracture, 0, 3, owner: after.Seat))
                        events.Add(new(EventKind.Afflicted, i, Status: Status.Fracture) { Owner = after.Seat });
                    break;
                case Infusion.Mirror:
                    foreach (var wound in after.Wounds.Active)
                        if (effects.Apply(wound.Kind, wound.Power, wound.Turns, nextAt: wound.NextAt, owner: after.Seat))
                            events.Add(new(EventKind.Afflicted, i, Status: wound.Kind) { Owner = after.Seat });
                    break;
                case Infusion.Ash:
                    var burn = effects.Active.FirstOrDefault(e => e.Kind == Status.Burn);
                    if (burn == null) break;
                    shield += effects.DamagePerTurn(burn, enemy.Defense) * burn.Turns;
                    effects.Remove(Status.Burn);
                    events.Add(new BattleEvent(EventKind.Extinguish, i).By(after.Seat, burn));
                    break;
                case Infusion.Chime:
                    int count = effects.ExtendDamage(2, Infusions.ExtensionLimit);
                    if (count > 0) events.Add(new(EventKind.Extend, i, count));
                    break;
            }
        }
        return shield;
    }
}

using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

// Compare a single purchase with the same loadout, round, roster and random rolls.
// Ignore names and plan flags: an unused rule must not pass by changing its own description.
internal static class TrainingExamples
{
    public static Character Veteran(CharacterClassEnum kind)
    {
        var hero = Hero(kind);
        hero.GainExperience(10000);
        return hero;
    }

    public static bool ChangesFight(Character before, Character after) =>
        before.Stats() != after.Stats() || ChangesTurn(before, after);

    public static bool ChangesTurn(Character before, Character after)
    {
        // Five cases isolate each pre-existing wound. Applying all of them
        // at once would hide effects such as poison -> shock and shock -> burn.
        var statuses = Enum.GetValues<Status>();
        int extra = 6 + statuses.Length;
        for (int mode = 0; mode < extra + 5; mode++)
        {
            var first = Foe(mode == extra ? EnemyKind.Keeper : EnemyKind.Guard,
                life: 3000, blocking: mode == 2 || mode == extra + 1) with
            { Defense = new(85, 32, 28) };
            if (mode == 1) first.Health = 290;
            // Keep the enemy outside automatic execution range for the Assassin's finishing hit.
            if (mode == extra + 1) first.Health = 960;
            // Antidote needs a single poisoned attacker strong enough to break through Guard.
            if (mode == extra + 4)
            {
                first = first with { Strength = 180 };
                first.Effects.Apply(Status.Poison, 12, 4);
            }
            if (mode == 3) first.Health = 1;
            if (mode >= 6 && mode < extra)
            {
                var status = statuses[mode - 6];
                first.Effects.Apply(status, status is Status.Shock or Status.Fracture ? 0 : 8, 3);
            }
            else if (mode > 0 && mode < 6)
            {
                first.Effects.Apply(Status.Poison, 8, 3);
                first.Effects.Apply(Status.Bleed, 6, 3);
                first.Effects.Apply(Status.Shock, 0, 3);
                first.Effects.Apply(Status.Fracture, 0, 3);
                first.Effects.Apply(Status.Burn, 5, 3);
            }
            // A lone shield tests bypassing the block on a repeated spell.
            bool repeat = mode == extra + 3;
            if (repeat) first.Blocking = true;
            var targets = mode == 1 || repeat || mode == extra + 4 ? new[] { first } : [first, Foe(life: 3000)];
            var state = Fight(before, targets);
            // Exercise a response before the next decision and periodic damage for fast heroes.
            first.Readiness = Initiative.Threshold / 3;
            if (mode == 3 || mode == 4) state.Slows.Apply(20, Initiative.Tick);
            state.Life /= 2;
            state.Mana = mode switch { 4 => 4, 6 => 0, _ => before.Stats().Mana };
            state.Barrier = mode == 5 ? 10 : 0;
            state.Guarded = mode == 2;
            state.LastAttack = repeat ? before.Skills[0] : mode == 1 ? SkillId.Basic : before.Profile.Second;
            state.LastTarget = mode switch { 0 => null, 4 => 1, _ => 0 };
            state.BuffTurns = mode == 5 ? 1 : 0;
            if (mode == extra + 2) state.Charge = Rhythm.For(before.Class).Limit;
            var commands = before.Skills.Append(SkillId.Basic).Select(id => Command.Attack(id))
                .Append(Command.Guard).Append(Command.Flask);
            if (state.CanEmpower(before)) commands = commands.Append(Command.Empower(SkillId.Basic));
            foreach (var cmd in commands)
                for (int seed = 0; seed < 24; seed++)
                {
                    var oldTurn = new Combat(before, state, seed).Commit(cmd);
                    var newTurn = new Combat(after, state, seed).Commit(cmd);
                    if ((oldTurn is null) != (newTurn is null)) return true;
                    if (oldTurn == null || newTurn == null) continue;
                    var a = oldTurn.Next;
                    var b = newTurn.Next;
                    if ((a.Mana, a.Life, a.Barrier, a.Charge, a.BuffTurns) !=
                        (b.Mana, b.Life, b.Barrier, b.Charge, b.BuffTurns)) return true;
                    for (int i = 0; i < a.Enemies.Count; i++)
                        if (a.Enemies[i].Health != b.Enemies[i].Health ||
                            !a.Enemies[i].Slows.Active.SequenceEqual(b.Enemies[i].Slows.Active) ||
                            !a.Enemies[i].Effects.Active.SequenceEqual(b.Enemies[i].Effects.Active)) return true;
                }
        }
        return false;
    }
}

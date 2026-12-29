using static BossOfTheDungeons.Domain.Heroes.CharacterClassEnum;

namespace BossOfTheDungeons.Tests.Simulation;

internal static class PartyTactics
{
    internal static readonly CharacterClassEnum[][] Teams =
    [
        [Warrior, Mage, Ranger, Shadow],
        [Rogue, Ranger, Shadow, Mage],
        [Warrior, Warrior, Warrior, Warrior],
        [Paladin, Thief, ShadowMage, Warrior]
    ];
    internal static readonly District[] Order = [District.Foundry, District.Gardens, District.Observatory, District.Heart];

    internal static Build Plan(CharacterClassEnum kind)
    {
        var path = kind switch
        {
            Warrior => Ascendancy.Berserker,
            Mage => Ascendancy.Elementalist,
            Shadow => Ascendancy.Trickster,
            Ranger => Ascendancy.Marksman,
            Rogue => Ascendancy.Breaker,
            Paladin => Ascendancy.Templar,
            Thief => Ascendancy.Arsonist,
            ShadowMage => Ascendancy.Alchemist,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var pair = BuildPairs.Tactical(kind, path);
        return (kind == Warrior ? pair.B : pair.A).Plan;
    }

    internal static PartyDecision.Act Move(PartyBattle battle)
    {
        int seat = battle.ActiveSeat!.Value;
        var member = battle.Members[seat];
        var hero = battle.Heroes[seat];
        bool Can(Command action) => battle.Blocked(new(seat, action)) == null;
        if (member.Life * 5 < hero.Stats().Life * 3 && Can(Command.Flask)) return new(seat, Command.Flask);
        int wait = Initiative.Wait(member.HeroReadiness - Initiative.Threshold, Initiative.Rate(member.HeroInitiative));
        bool wave = member.NextWave is int tick && tick * Initiative.Tick - battle.Time < wait;
        if (wave && Can(Command.Guard)) return new(seat, Command.Guard);

        int target = member.Provoker ?? Enumerable.Range(0, battle.Enemies.Count)
            .Where(i => battle.Enemies[i].Alive).MinBy(i => battle.Enemies[i].Health);
        var best = Command.Attack(SkillId.Basic, target);
        int score = int.MinValue;
        foreach (var skill in hero.Skills.Append(SkillId.Basic))
        {
            var action = Command.Attack(skill, target);
            if (member.CanInterrupt(target) && battle.Enemies[target].Energy >= 2 && Can(Command.Interrupt(skill, target)))
                action = Command.Interrupt(skill, target);
            else if (member.CanEmpower(hero) && Can(Command.Empower(skill, target)))
                action = Command.Empower(skill, target);
            if (battle.Preview(new(seat, action)) is not { Next: var after }) continue;
            var actor = after.Members[seat];
            int value = actor.Life + actor.Barrier + actor.Mana * 2 -
                after.Enemies.Where(e => e.Alive).Sum(e => e.Health + e.Strength -
                    e.Effects.Damage(e.Defense, remaining: true) / 2);
            if (value <= score) continue;
            score = value;
            best = action;
        }
        return new(seat, best);
    }
}

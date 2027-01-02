namespace BossOfTheDungeons.Domain.Heroes;

public enum PathBonus
{
    Damage, MissingLife, Armour, WoundPower, ManaCost, Ward, Heal, Leech, Mana,
    Slow, Fracture, Shock, Bleed, Burn, Poison, Extend
}

// The same values drive the purchase card, the hit and validation of its public event.
internal sealed record PathRule(Discipline Source, string Name, Trigger When, PathBonus Bonus, int Value)
{
    internal Node Describe()
    {
        string result = Bonus switch
        {
            PathBonus.Damage => $"+{Value}% к урону попадания",
            PathBonus.MissingLife => $"к урону прибавляется {Value}% недостающего вам здоровья",
            PathBonus.Armour => $"к урону прибавляется {Value}% вашей брони",
            PathBonus.WoundPower => $"к урону прибавляется {Value}% силы всех ран цели за такт",
            PathBonus.ManaCost => $"+{Value} урона за каждую единицу цены приёма в мане",
            PathBonus.Ward => $"барьер в {Value}% вашего запаса здоровья",
            PathBonus.Heal => $"лечение на {Value}% вашего запаса здоровья",
            PathBonus.Leech => $"вы лечитесь на {Value}% нанесённого урона",
            PathBonus.Mana => $"+{Value} маны",
            PathBonus.Slow => $"инициатива цели −{Value}% на два такта",
            PathBonus.Fracture => $"излом на {Value} т",
            PathBonus.Shock => $"шок на {Value} т",
            PathBonus.Bleed => Wound("кровотечение"),
            PathBonus.Burn => Wound("поджог"),
            PathBonus.Poison => Wound("доза яда"),
            PathBonus.Extend => $"все раны цели длятся ещё {Value} т., максимум {Infusions.ExtensionLimit} тактов",
            _ => throw new ArgumentOutOfRangeException(nameof(Bonus))
        };
        return new(Name, $"{TalentSchools.Condition(When)} — {result}. Раз за ход.");
        string Wound(string kind) => $"{kind} на 3 такта, сила за такт — {Value}% урона попадания";
    }

    internal bool Accepts(int amount) => amount > 0 && Bonus switch
    {
        PathBonus.Shock or PathBonus.Fracture or PathBonus.Slow => amount == Value,
        PathBonus.Mana => amount <= Value,
        PathBonus.Extend => amount <= Effects.PoisonCap + 2,
        _ => true
    };
}

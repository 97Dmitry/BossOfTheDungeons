namespace BossOfTheDungeons.Domain.Battles;

// Percentages of the fallen enemy's maximum life, before each survivor's mitigation.
public readonly record struct DeathBlast(int Base, int Wounded, int Burning, int Pyre, int Bleeding)
{
    internal static DeathBlast For(Character hero, bool bell) => new(
        (bell ? 20 : 0) + (hero.Has(Discipline.Detonation) ? 12 : 0),
        hero.Has(Discipline.GraveTide) ? 16 : 0,
        hero.Has(Discipline.SmokeBlast) ? 18 : 0,
        hero.Has(Talent.Pyre) ? 16 : 0,
        hero.Has(Talent.PowderKeg) ? 16 : 0);

    public int Percent(bool poison = false, bool bleed = false, bool burn = false, bool marked = false) =>
        Base + (poison || bleed || burn || marked ? Wounded : 0) + (bleed ? Bleeding : 0) +
        (burn || marked ? Burning : 0) + (marked ? Pyre : 0);

    internal int AtDeath(Effects wounds) => Percent(wounds.Has(Status.Poison), wounds.Has(Status.Bleed),
        wounds.Has(Status.Burn), Pyre > 0 && wounds.Active.Any(e => e.Explosive));
}

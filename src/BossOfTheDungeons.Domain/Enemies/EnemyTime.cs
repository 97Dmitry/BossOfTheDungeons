namespace BossOfTheDungeons.Domain.Enemies;

public sealed partial record Enemy
{
    public int Readiness { get; internal set; }
    public SlowEffects Slows { get; init; } = new();
    public float Initiative => Domain.Battles.Initiative.Calculate(Domain.Battles.Initiative.Base(Kind), Slows.Percent);
}

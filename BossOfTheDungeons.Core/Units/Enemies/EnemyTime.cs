using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Units;

public sealed partial record Enemy
{
    public int Readiness { get; internal set; }
    public SlowEffects Slows { get; init; } = new();
    public float Initiative => Dungeons.Initiative.Calculate(Dungeons.Initiative.Base(Kind), Slows.Percent);
}

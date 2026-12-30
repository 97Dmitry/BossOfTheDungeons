namespace BossOfTheDungeons.Presentation.Battles;

// Share the localized tactical facts before either client lays them out.
public sealed record InspectionNote(string Heading, string Description);

public static class EnemyInspection
{
    public static IEnumerable<InspectionNote> Describe(Battle battle, int target, HeroStats stats, bool immune)
    {
        string heading = battle.Enemies[target].Name;
        foreach (var line in BattleLog.Inspect(battle, target, stats, immune))
        {
            if (string.IsNullOrWhiteSpace(line.Text)) continue;
            if (line.Color == Tone.Gold) heading = line.Text;
            yield return new(heading, line.Text);
        }
    }
}

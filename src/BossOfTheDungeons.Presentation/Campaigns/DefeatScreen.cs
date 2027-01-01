namespace BossOfTheDungeons.Presentation.Campaigns;

internal static class DefeatScreen
{
    public static void Summary(Panel panel, DefeatAnalysis report)
    {
        var hit = report.Cause;
        string cause = hit.Kind switch
        {
            EventKind.EnemyStrike => report.Fatal.Before.Enemies[hit.Subject].Name,
            EventKind.WoundDamage => "урон от состояний",
            EventKind.Wave => "волна Пролома",
            EventKind.Collapse => "обрушение свода",
            _ => throw new ArgumentOutOfRangeException(nameof(report))
        };
        panel.Add($"Время {TacticalInfo.Time(report.Fatal.Result.Next.Time)} · {cause}" +
            (hit.Amount > 0 ? $" −{hit.Amount}" : ""), Tone.Red);
    }

    public static void Open(BattleReview review, Menu menu, Campaign? run = null, bool readOnly = false)
    {
        if (review.Defeat == null)
        {
            Chronicle.ShowTurns(review, menu, run, readOnly: readOnly);
            return;
        }
        var page = Build(review);
        while (!menu.Exiting && menu.Choose(page) == 0)
            Chronicle.ShowTurns(review, menu, run, readOnly: readOnly);
    }

    internal static Page Build(BattleReview review)
    {
        var report = review.Defeat!;
        var header = new Panel();
        Summary(header, report);
        var panel = new Panel { "Журнал показывает фактический исход боя. В разборе можно выбрать другое действие и сравнить его с вашим." };
        panel.Space();
        panel.Title($"В походе: {Labels.ActionName(report.Fatal.Command)}");
        BattleLog.Append(panel, report.Fatal.Result);
        return new Page("Причина гибели", [new("Разобрать бой", Color: Tone.Teal)], _ => panel)
        {
            Header = header,
            Tag = "ЖУРНАЛ",
            Aside = _ => Illustrations.Hero(review.Hero.Class)
        };
    }
}

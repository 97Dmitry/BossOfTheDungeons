using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static void DescribeWorkshop(Panel lines, PartyCampaign run, int seat)
    {
        var hall = run.CurrentHall!;
        lines.Add(hall.Description);
        if (!hall.Encounter.Hazards.IsEmpty)
            lines.Add(string.Join(" · ", hall.Encounter.Hazards.Select(h => Dungeon.Describe(h).Name)));
        if (run.LastRewards[seat] is { } reward)
            lines.Add($"Последняя награда · {WorkshopText.Prize(reward)}");
        if (run.Battle != null) return;

        if (run.State == CampaignState.Victory)
            lines.Add($"Маршрут пройден · залов {run.Cleared}. Пробная добыча остаётся в мастерской.");
        else if (run.State == CampaignState.Crossroads && run.Pending == null)
        {
            lines.Add("Лидер предлагает выход. Путь и награду подтверждают все живые герои.");
            foreach (var exit in hall.Exits)
                lines.Add($"[{exit.Symbol}] {exit.Name} → {Destination(exit)} · {WorkshopText.Prize(exit.Reward)}");
        }
        var hero = run.Heroes[seat];
        lines.Add($"Уровень {hero.Level} · золото {hero.Gold} · осколки {hero.Shards} · фляга {hero.Flasks}");
    }

    private static string Destination(WorkshopExit exit) => exit.Next?.Name ?? "Конец пути";

    private static Panel WorkshopTerms(WorkshopExit exit)
    {
        var lines = new Panel
        {
            $"[{exit.Symbol}] {exit.Name} → {Destination(exit)}",
            exit.Description,
            $"Каждому живому герою · {WorkshopText.Prize(exit.Reward)}"
        };
        if (exit.Next is { } next)
            lines.Add("Следующий бой · " + string.Join(", ",
                next.Encounter.Enemies.Select(e => Bestiary.Get(e.Kind).Name)));
        return lines;
    }
}

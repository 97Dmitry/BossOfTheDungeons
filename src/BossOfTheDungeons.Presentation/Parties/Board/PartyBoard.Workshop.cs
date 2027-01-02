using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static void DescribeWorkshop(Panel lines, PartyCampaign run, int seat)
    {
        var hall = run.CurrentHall!;
        // Clients identify votes and pauses by line prefix. Always label author text.
        lines.Add($"Зал · {hall.Description}");
        lines.Title(WorkshopText.Title(hall.EncounterInfo));
        lines.Add($"Встреча · {hall.EncounterInfo.Description}");
        if (!hall.Encounter.Hazards.IsEmpty)
            lines.Add(string.Join(" · ", hall.Encounter.Hazards.Select(h => Dungeon.Describe(h).Name)));
        if (run.LastRewards[seat] is { } reward && run.LastRewardInfo is { } info)
        {
            lines.Add($"Последняя награда · {WorkshopText.Title(info)} · {WorkshopText.Prize(reward)}");
            lines.Add($"Награда · {info.Description}");
        }
        if (hall.Budget > 0) lines.Add($"Таланты отряда · осталось {run.WorkshopProgress.Remaining} из {hall.Budget} очк.");
        if (run.Battle != null) return;

        if (run.State == CampaignState.Victory)
            lines.Add($"Маршрут пройден · залов {run.Cleared}. Пробная добыча остаётся в мастерской.");
        else if (run.State == CampaignState.Crossroads && run.Pending == null)
        {
            lines.Add("Лидер предлагает выход. Путь и награду подтверждают все живые герои.");
            foreach (var exit in hall.Exits)
            {
                lines.Add($"[{exit.Symbol}] {exit.Name} → {Destination(exit)}");
                lines.Add($"{WorkshopText.Title(exit.RewardInfo)} · {WorkshopText.Prize(exit.Reward)}");
                if (exit.Talent is { } talent)
                {
                    lines.Add($"Талант · {WorkshopText.Offer(talent)}");
                    if (run.WorkshopProgress.Blocked(talent) is { } reason) lines.Add($"Закрыто · {reason}");
                }
            }
        }
        var hero = run.Heroes[seat];
        lines.Add($"Уровень {hero.Level} · золото {hero.Gold} · осколки {hero.Shards} · фляга {hero.Flasks}");
    }

    private static string Destination(WorkshopExit exit) => exit.Next?.Name ?? "Конец пути";

    private static Panel WorkshopTerms(PartyCampaign run, WorkshopExit exit)
    {
        var lines = new Panel
        {
            $"[{exit.Symbol}] {exit.Name} → {Destination(exit)}",
            WorkshopText.Title(exit.RewardInfo),
            $"Каждому живому герою · {WorkshopText.Prize(exit.Reward)}"
        };
        if (exit.Talent is { } talent)
        {
            lines.Add($"Талант · {WorkshopText.Offer(talent)}");
            lines.Add($"Очки отряда · {run.WorkshopProgress.Remaining} → {run.WorkshopProgress.Remaining - talent.Cost}");
            lines.Add(WorkshopText.Effect(talent));
            lines.Add(WorkshopText.Requirements(talent));
        }
        lines.Add($"Выход · {exit.Description}");
        lines.Add($"Награда · {exit.RewardInfo.Description}");
        if (exit.Next is { } next)
        {
            lines.Add(WorkshopText.Title(next.EncounterInfo));
            lines.Add($"Встреча · {next.EncounterInfo.Description}");
            lines.Add("Следующий бой · " + string.Join(", ",
                next.Encounter.Enemies.Select(e => Bestiary.Get(e.Kind).Name)));
        }
        return lines;
    }
}

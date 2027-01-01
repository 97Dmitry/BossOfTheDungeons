using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Application.Workshop;

public static class WorkshopText
{
    public static string Title(string name, string symbol) => $"[{symbol}] {name}";
    public static string Title(WorkshopLabel label) => Title(label.Name, label.Symbol);

    public static string Prize(Rewards reward)
    {
        List<string> parts = [];
        if (reward.Gold > 0) parts.Add($"+{reward.Gold} золота");
        if (reward.Experience > 0) parts.Add($"+{reward.Experience} опыта");
        if (reward.Shards > 0) parts.Add($"+{reward.Shards} оск.");
        if (reward.HealPercent > 0) parts.Add($"лечение {reward.HealPercent}%");
        return string.Join(" · ", parts);
    }

    public static string Dangers(Hall hall) => hall.Hazards.IsEmpty ? "Без условий" :
        string.Join(", ", hall.Hazards.Select(h => Dungeon.Describe(h).Name));

    public static string Opponents(Hall hall) =>
        string.Join(", ", hall.Enemies.Select(e => Bestiary.Get(e.Kind).Name));

    public static string Destination(HallPack pack, Passage exit) =>
        exit.Target == null ? "Конец пути" : pack.Find(exit.Target).Name;
}

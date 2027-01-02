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

    public static string Effect(TalentSource node)
    {
        var effect = Talents.Describe(WorkshopCatalog.Effects[node.Effect]);
        return $"«{effect.Name}» · {effect.Effect}";
    }

    public static string Offer(WorkshopTalent talent) =>
        $"{talent.Group} · {talent.Name} · {talent.Cost} очк.";

    public static string Requirements(WorkshopTalent talent)
    {
        string entry = talent.Parents.IsEmpty ? "Без условий" :
            "Сначала изучите " + string.Join(" или ", talent.Parents.Select(p => $"«{p.Name}»"));
        return talent.Excludes.IsEmpty ? entry :
            entry + ". Исключает " + string.Join(", ", talent.Excludes.Select(p => $"«{p.Name}»"));
    }

    public static string Effect(WorkshopTalent talent) => Talents.Describe(talent.Effect).Effect;

    public static string Dangers(Hall hall) => hall.Hazards.IsEmpty ? "Без условий" :
        string.Join(", ", hall.Hazards.Select(h => Dungeon.Describe(h).Name));

    public static string Opponents(Hall hall) =>
        string.Join(", ", hall.Enemies.Select(e => Bestiary.Get(e.Kind).Name));

    public static string Destination(HallPack pack, Passage exit) =>
        exit.Target == null ? "Конец пути" : pack.Find(exit.Target).Name;
}

namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static string MapKey(AtlasRoute map) =>
        $"map.{(map.Direct ? 1 : 0)}{(map.Siege ? 1 : 0)}{(map.RaisedAlarm ? 1 : 0)}";

    private static IEnumerable<AtlasRoute> Maps(PartyCampaign run, int seat)
    {
        if (seat != run.Leader || run.Atlas is not { Active: null } city || !PartyBattle.CanBegin(run.Heroes))
            yield break;
        // The unmodified three-stage route already has entries on the main board.
        foreach (bool direct in new[] { false, true })
        {
            if (direct) yield return new(true);
            yield return new(direct, Siege: true);
            yield return new(direct, RaisedAlarm: true);
            if (city.Has(AtlasTalent.DoubleHazard)) yield return new(direct, true, true);
        }
    }

    private static void MapInfo(Panel lines, Atlas city, AtlasRoute map)
    {
        if (map.Direct)
        {
            lines.Add($"Два боя. После первого +{AtlasRoute.AlarmCost} тревоги. Второй отряд и его добычу пропускаем.");
            lines.Add($"В Проломе у правителя +{AtlasRoute.DirectBreachPower}% силы сверх тревоги.");
            if (city.Has(AtlasTalent.Recovery))
                lines.Add($"Перед правителем +{AtlasRoute.DirectRecovery}% жизни.");
        }
        else
        {
            lines.Add($"Три боя. После каждого отряда +{Atlas.Recovery}% жизни.");
            if (city.Has(AtlasTalent.Guides)) lines.Add("После первого боя −1 тревога.");
        }
        if (map.Siege) lines.Add("Осада · жизнь врагов ×1,2.");
        if (map.RaisedAlarm) lines.Add($"Поднятая тревога · старт {map.StartingAlarm}/{Atlas.MaxAlarm}.");
        if (map.Modified)
            lines.Add($"За правителя ещё {map.RulerGold(city.Has(AtlasTalent.Cartography))} з. · {map.RulerShards} оск.");
        lines.Add($"Каждый такт сверх {Atlas.Pace} даёт +1 тревоги. За деление +{Atlas.AlarmPower}% силы врагов.");
    }

    private static void AddTerms(Panel lines, PartyCampaign run, int seat, Decision decision, Dungeon? room)
    {
        switch (decision)
        {
            case Decision.Sign sign when run.Offer(seat, sign) is { } contract:
                lines.Add($"Ваша награда · {Labels.SlotName(sign.Slot)}");
                lines.AddRange(GearInfo.Compare(run.Heroes[seat], contract.Reward, sign.Slot));
                break;
            case Decision.Enter entry when run.Contracts[seat]?.BreaksOn(entry.Route) == true:
                lines.Add("Повтор зала сорвёт контракт для всего отряда.");
                break;
            case Decision.LearnAtlas learn:
                lines.Add(learn.Talent switch
                {
                    AtlasTalent.Supplies => "Каждый отряд даёт ещё один осколок в вылазке.",
                    AtlasTalent.Essences => "Удвоить первую эссенцию вылазки.",
                    AtlasTalent.Guides => "На обычном пути после первого боя −1 тревога.",
                    AtlasTalent.Recovery => $"На прямом пути перед правителем +{AtlasRoute.DirectRecovery}% жизни.",
                    AtlasTalent.Cartography => $"Карта с опасностями · ещё {AtlasRoute.MapGold} золота за правителя.",
                    _ => "Можно совместить Осаду и Поднятую тревогу."
                });
                lines.Add("В Сердце и испытании дерево не действует.");
                break;
            case Decision.Venture or Decision.Trial when room?.Visit is { } visit:
                if (!visit.Trial && visit.District != District.Heart && visit.Stage == 1)
                    MapInfo(lines, run.Atlas!, visit.Route);
                // Scout is seat-specific. A fallen observer gets the same public risks
                // as the leader, never the leader's personal preview.
                if (run.Alive(seat)) Loot(lines, "За победу", visit.Prize);
                else lines.Add("Вы не участвуете в этом бою.");
                break;
            case Decision.Extract:
                Loot(lines, "Вы получите", run.Cargo[seat]);
                break;
        }
    }

    private static void Loot(Panel lines, string title, Rewards reward)
    {
        lines.Add($"{title} · {reward.Gold} з. · {reward.Shards} оск.");
        if (reward.HealPercent > 0) lines.Add($"Лечение {reward.HealPercent}%");
        if (reward.Experience > 0) lines.Add($"Опыт {reward.Experience}");
        foreach (var rescue in reward.RescueItems) lines.Add(Rescues.Name(rescue));
        foreach (var item in reward.Drops) lines.AddRange(GearInfo.Describe(item));
        foreach (var id in reward.Trophies) lines.Add($"Страница · {Skill.Get(id).Name}");
        EssenceScreen.Drops(lines, reward);
    }
}

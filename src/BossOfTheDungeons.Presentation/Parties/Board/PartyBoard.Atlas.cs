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
            lines.Add($"Два боя. После первого +{AtlasRoute.AlarmCost} к тревоге. Вы пропустите второй отряд и его добычу.");
            lines.Add($"В Проломе тревога усиливает правителя, а прямой путь даёт ему ещё +{AtlasRoute.DirectBreachPower}% силы.");
            if (city.Has(AtlasTalent.Recovery))
                lines.Add($"Перед боем с правителем +{AtlasRoute.DirectRecovery}% жизни.");
        }
        else
        {
            lines.Add($"Три боя. После первых двух побед +{Atlas.Recovery}% жизни за каждую.");
            if (city.Has(AtlasTalent.Guides)) lines.Add("После первого боя −1 к тревоге, минимум 0.");
        }
        if (map.Siege) lines.Add("Осада · жизнь врагов ×1,2.");
        if (map.RaisedAlarm) lines.Add($"Поднятая тревога · старт {map.StartingAlarm}/{Atlas.MaxAlarm}.");
        if (map.Modified)
            lines.Add($"За победу над правителем ещё {map.RulerGold(city.Has(AtlasTalent.Cartography))} з. · {map.RulerShards} оск.");
        lines.Add($"За каждый такт после {Atlas.Pace}-го +1 к тревоге. Каждое деление даёт врагам в следующем бою +{Atlas.AlarmPower}% силы.");
    }

    private static void AddTerms(Panel lines, PartyCampaign run, int seat, Decision decision, Dungeon? room)
    {
        switch (decision)
        {
            case Decision.Cache { Open: true } when run.Cache is { } cache:
                var hero = run.Heroes[seat];
                lines.Add(run.Alive(seat)
                    ? $"У вас останется {hero.Gold - cache.Price} з. · станет {hero.Shards + cache.Shards} оск."
                    : "Павшие не платят и не получают осколков.");
                break;
            case Decision.Sign sign when run.Offer(seat, sign) is { } contract:
                lines.Add($"Ваша награда · {Labels.SlotName(sign.Slot)}");
                lines.AddRange(GearInfo.Compare(run.Heroes[seat], contract.Reward, sign.Slot));
                break;
            case Decision.Enter entry when run.Contracts[seat]?.BreaksOn(entry.Route) == true:
                lines.Add("Повторный вход в этот зал сорвёт контракт для всего отряда.");
                break;
            case Decision.LearnAtlas learn:
                lines.Add(learn.Talent switch
                {
                    AtlasTalent.Supplies => "За каждый побеждённый отряд в вылазке вы получите ещё один осколок.",
                    AtlasTalent.Essences => "Первую эссенцию в вылазке вы получите в двойном количестве.",
                    AtlasTalent.Guides => "На обычном пути после первого боя −1 к тревоге, минимум 0.",
                    AtlasTalent.Recovery => $"На прямом пути перед боем с правителем +{AtlasRoute.DirectRecovery}% жизни.",
                    AtlasTalent.Cartography => $"На карте с опасностями победа над правителем принесёт ещё {AtlasRoute.MapGold} золота.",
                    _ => "Можно совместить Осаду и Поднятую тревогу."
                });
                lines.Add("В Сердце и в испытании таланты Атласа не действуют.");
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

    private static void Crossroads(Panel lines, PartyCampaign run, int seat)
    {
        var city = run.Atlas!;
        var last = city.Visits[^1];
        lines.Title($"{last.Name} · пройдено {last.Position} · тревога {city.Alarm}/{Atlas.MaxAlarm}");
        if (!run.Alive(seat)) return;
        var cargo = run.Cargo[seat];
        lines.Add($"При выходе · {cargo.Gold} з. · {cargo.Shards} оск. · вещей {cargo.Drops.Length}");
        foreach (var (_, label, action) in Entrances(run, null))
        {
            if (run.Scout(seat, action)?.Visit is not { } visit) continue;
            var prize = visit.Prize;
            lines.Add($"{label} · +{prize.Gold} з. · +{prize.Shards} оск. · вещей {prize.Drops.Length}");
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

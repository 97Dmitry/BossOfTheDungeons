using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal static class AtlasMenu
{
    public static IEnumerable<Choice> Refuge(Campaign run)
    {
        var city = run.Atlas!;
        foreach (District id in Enum.GetValues<District>())
        {
            var node = Atlas.Describe(id);
            string seal = city.Seals.Contains(id) ? "Печать получена. " : "";
            string overview = $"Ранг {city.Rank} · Корон {city.Crowns} · Печатей {city.Seals.Count}/3.";
            yield return new(node.Name, $"{overview} {seal}{node.Effect}",
                id == District.Heart && !city.HeartOpen ? "Соберите три печати." : null,
                Open: () => id == District.Heart ? Stakes(run, id, null) : Paths(run, id));
        }
        yield return new("Четыре правителя", $"Выберите порядок трёх поединков, затем сразитесь с Именником. " +
            $"Всё испытание проходит в Проломе. {(city.TrialComplete ? "Уже пройдено." : "")}",
            !city.Complete ? "Нужно три короны." : null, Open: () => new(Screen.Trial, "Первый правитель", Rulers(run).ToArray()));
        yield return new("Таланты Атласа", $"Очков {city.Points}. Улучшайте маршруты трёх районов. В Сердце города и испытании дерево не действует.",
            Open: () => Tree(run));
        yield return new("Оберег", $"Выбран · {Keepsakes.Describe(run.Hero.Keepsake).Name}. За первую победу над правителем района вы получите оберег.",
            city.Unlocked.Count == 0 ? "Победите правителя." : null, Open: () => Charms(run));
    }

    private static Sheet Paths(Campaign run, District id)
    {
        var city = run.Atlas!;
        var rows = new List<Choice>();
        foreach (bool direct in new[] { false, true })
            foreach (bool siege in new[] { false, true })
                foreach (bool alarm in new[] { false, true })
                {
                    var route = new AtlasRoute(direct, siege, alarm);
                    string name = (direct ? "Прямой" : "Обычный") + (siege ? " · Осада" : "") + (alarm ? " · Тревога" : "");
                    string danger = direct ? $"Минуете вторую группу. Тревога +{AtlasRoute.AlarmCost}. В Проломе правитель сильнее на {AtlasRoute.DirectBreachPower}%. " : "";
                    if (siege) danger += "Здоровье врагов +20%. ";
                    if (alarm) danger += $"Начальная тревога {route.StartingAlarm}. ";
                    int gold = route.RulerGold(city.Has(AtlasTalent.Cartography));
                    var bonus = route.Modified ? $"За правителя дополнительно · золото +{gold} · осколки +{route.RulerShards}. " : "";
                    string detail = $"Боёв {route.Battles}. {danger}{bonus}При поражении вы потеряете добычу вылазки.";
                    rows.Add(new(name, detail, siege && alarm && !city.Has(AtlasTalent.DoubleHazard)
                        ? "Требуется «Картография II»." : null,
                        Open: () => Stakes(run, id, route == default ? null : route)));
                }
        return new(Screen.Atlas, Atlas.Describe(id).Name, rows);
    }

    private static Sheet Stakes(Campaign run, District id, AtlasRoute? route)
        => new(Screen.Atlas, "Ставка", Ventures(run, id, route).ToArray());

    private static IEnumerable<Choice> Ventures(Campaign run, District id, AtlasRoute? route)
    {
        foreach (bool peril in new[] { false, true })
        {
            var order = new Decision.Venture(id, peril, route);
            if (run.Scout(order) is not { } room) continue;
            yield return Enter(run, room, order, peril ? "Пролом" : "Дозор");
        }
    }

    private static Choice Enter(Campaign run, Dungeon room, Decision.Encounter order, string name)
    {
        var visit = room.Visit!;
        var prize = visit.Prize;
        string wave = visit.Peril ? $"Волна каждые {Crossing.WaveInterval} такта. " : "";
        string items = string.Join(", ", prize.Drops.Select(item => item.Name));
        string stakes = run.Rules.OneLife ? "Поражение завершит поход. " : "";
        string detail = $"{visit.Name} · {visit.Position} · Тревога {visit.Alarm}. {CampMenu.Scout(room)}. " +
            $"{stakes}{wave}{CampMenu.Cargo(prize)}. {items}";
        return CampMenu.Encounter(run, name, detail, order, room: room);
    }

    private static IEnumerable<Choice> Rulers(Campaign run)
    {
        foreach (District id in Enum.GetValues<District>())
        {
            var order = new Decision.Trial(id);
            if (run.Scout(order) is { } room) yield return Enter(run, room, order, Atlas.Describe(id).Name);
        }
    }

    public static Choice[] Crossroads(Campaign run)
    {
        var city = run.Atlas!;
        var onward = city.InTrial ? Rulers(run) : Ventures(run, city.Active!.Value, null);
        string cargo = CampMenu.Cargo(city.Cargo);
        return [
            .. onward,
            new("Забрать добычу", $"Закончить вылазку и вернуться в убежище. {cargo}", Order: new Decision.Extract()),
            new("Осмотреть груз", $"{cargo}. При поражении вы потеряете добычу вылазки.",
                Open: () => new(Screen.Atlas, "Груз", CampMenu.Contents(city.Cargo).ToArray())),
            Growth.Switch(run.Hero)
        ];
    }

    private static Sheet Charms(Campaign run)
    {
        var rows = run.Atlas!.Unlocked.Order().Prepend(Keepsake.None).Select(id =>
        {
            var node = Keepsakes.Describe(id);
            return new Choice(node.Name, node.Effect, run.Hero.Keepsake == id ? "Уже выбрано." : null, new Decision.Carry(id));
        });
        return new(Screen.Atlas, "Обереги", rows.ToArray());
    }

    private static Sheet Tree(Campaign run)
    {
        var city = run.Atlas!;
        var nodes = Enum.GetValues<AtlasTalent>().Select(id =>
        {
            var node = Talent(id);
            string? blocked = city.CanLearn(id) ? null : city.Has(id) ? "Уже изучено." :
                city.Points == 0 ? "Нет очков Атласа." : "Откройте первый узел ветви.";
            return new Choice(node.Name, $"Очков {city.Points}. {node.Effect}", blocked, new Decision.LearnAtlas(id));
        });
        string question = $"Вернуть очки Атласа ({city.Talents.Count}) за {Atlas.RefundPrice} золота?";
        return new(Screen.Atlas, "Таланты Атласа", [.. nodes, new("Сбросить", question,
            city.Talents.Count == 0 ? "Нет вложенных очков." : EquipmentMenu.Shortfall(run.Hero.Gold, Atlas.RefundPrice),
            new Decision.RefundAtlas(), Confirmation: question)]);
    }

    private static Node Talent(AtlasTalent id) => id switch
    {
        AtlasTalent.Supplies => new("Снабжение I", "Один дополнительный осколок за каждый вражеский отряд."),
        AtlasTalent.Essences => new("Снабжение II", "Вместо первой найденной в вылазке эссенции вы получите две."),
        AtlasTalent.Guides => new("Проводники I", "На обычном пути после первой группы тревога снижается на одно деление."),
        AtlasTalent.Recovery => new("Проводники II", $"Лечение {AtlasRoute.DirectRecovery}% перед правителем на прямом пути."),
        AtlasTalent.Cartography => new("Картография I", $"+{AtlasRoute.MapGold} золота за правителя на пути с опасностями."),
        AtlasTalent.DoubleHazard => new("Картография II", "Можно выбрать осаду и повышенную тревогу одновременно."),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    public static string Outcome(ReturnTrip trip) => trip.Kind switch
    {
        ReturnKind.Lost => "Вылазка провалена",
        ReturnKind.Crowned => "Корона Атласа",
        ReturnKind.Conquered => "Район покорён",
        ReturnKind.TrialWon => "Испытание пройдено",
        _ => "Возвращение"
    };

    public static Choice[] ReturnRows(ReturnTrip trip)
    {
        string cargo = CampMenu.Cargo(trip.Cargo);
        if (trip.Kind == ReturnKind.Lost)
            return [new("В убежище", $"Герой выжил, но потерял добычу вылазки. {cargo}.")];
        string charm = trip.Unlocked != Keepsake.None ? $" Новый оберег · {Keepsakes.Describe(trip.Unlocked).Name}." : "";
        return [new("Продолжить", $"Вы вернулись в убежище с добычей. Тактов {trip.Rounds}. {cargo}.{charm}"), .. CampMenu.Contents(trip.Cargo)];
    }
}

namespace BossOfTheDungeons.Presentation.Expeditions;

internal sealed partial class AtlasScreen
{
    private static readonly (AtlasTalent Id, string Name, string Effect)[] Nodes =
    [
        (AtlasTalent.Supplies, "Снабжение I", "За победу над каждым отрядом вы получите ещё 1 осколок."),
        (AtlasTalent.Essences, "Снабжение II", "Первую эссенцию в вылазке вы получите вдвойне. Считается порядок врагов в зале."),
        (AtlasTalent.Guides, "Проводники I", "На обычном пути после первого боя тревога снизится на одно деление."),
        (AtlasTalent.Recovery, "Проводники II", $"На прямом пути вы восстановите {AtlasRoute.DirectRecovery}% жизни перед боем с правителем."),
        (AtlasTalent.Cartography, "Картография I", $"+{AtlasRoute.MapGold} золота за правителя на карте с одной или двумя опасностями."),
        (AtlasTalent.DoubleHazard, "Картография II", "Можно включить сразу обе опасности карты.")
    ];

    internal static string TalentName(AtlasTalent talent) => Nodes.First(n => n.Id == talent).Name;

    private Panel TreeOverview() => new()
    {
        { $"Дерево Атласа · свободно очков: {City.Points}", Tone.Teal },
        "За открытие Атласа вы получаете одно очко. За первую победу над правителем каждого из трёх районов — ещё по одному.",
        "Каждый узел стоит одно очко. Сначала откройте первый узел ветви. В Сердце города и в испытании дерево не действует.",
        $"Полный сброс за {Atlas.RefundPrice} золота. Боевые таланты сохраняются."
    };

    private void Tree()
    {
        int selected = 0;
        while (!Menu.Exiting)
        {
            var options = Nodes.Select((node, i) =>
            {
                bool active = City.Has(node.Id);
                string? blocked = City.CanLearn(node.Id) ? null : active ? "Узел уже открыт."
                    : i % 2 == 1 && !City.Has(Nodes[i - 1].Id) ? $"Сначала откройте «{Nodes[i - 1].Name}»."
                    : "Нет свободных очков Атласа.";
                return new Option(node.Name, active ? "" : "1 оч.", Tone.Teal, blocked, active ? "◆" : null);
            }).ToList();
            options.Add(new("Сбросить дерево", $"{Atlas.RefundPrice} з.", Tone.Ember,
                City.Talents.Count == 0 ? "Нет вложенных очков."
                : session.Hero.Gold < Atlas.RefundPrice ? "Не хватает золота." : null));
            Panel Details(int i)
            {
                var panel = new Panel();
                if (i < Nodes.Length) panel.Add(Nodes[i].Effect, Tone.Gold);
                else panel.Title($"Вернётся очков: {City.Talents.Count}");
                panel.AddRange(TreeOverview());
                return panel;
            }
            selected = Menu.Choose(new Page("Дерево Атласа", options, Details)
            {
                Header = new Panel { { $"Очки {City.Points} · Золото {session.Hero.Gold}", Tone.Gold } }
            }, selected);
            if (selected < 0) return;
            if (selected < Nodes.Length) session.Play(new Decision.LearnAtlas(Nodes[selected].Id));
            else if (Menu.Confirm("Сбросить дерево Атласа",
                $"Потратить {Atlas.RefundPrice} золота и вернуть все вложенные очки Атласа?", "Сбросить"))
                session.Play(new Decision.RefundAtlas());
        }
    }

    private void AddRouteOptions(List<Option> options, AtlasRoute route)
    {
        string? blocked = City.Has(AtlasTalent.DoubleHazard) ? null : "Нужна Картография II.";
        options.Add(new("Путь", route.Direct ? "прямой" : "обычный", Tone.Copper));
        options.Add(new("Осада", route.Siege ? "да" : "нет", Tone.Ember, route.RaisedAlarm ? blocked : null));
        options.Add(new("Поднятая тревога", route.RaisedAlarm ? "да" : "нет", Tone.Ember, route.Siege ? blocked : null));
    }

    private static string Ruler(District id) => Bestiary.Get(Atlas.Ruler(id)).Name;

    private static string Itinerary(AtlasRoute route, District id) =>
        $"{(route.Direct ? "Отряд" : "Отряд → отряд")} → {Ruler(id)}";

    private Panel RouteDetails(AtlasRoute route, int selected)
    {
        var panel = new Panel();
        if (selected == 2 && !route.Direct)
            panel.Add($"На прямом пути вы пропустите второй отряд и его добычу. После первого боя тревога вырастет на {AtlasRoute.AlarmCost} деления.");
        if (selected == 3 && !route.Siege)
            panel.Add($"Осада · жизнь врагов ×1,2. За правителя +{AtlasRoute.SiegeGold} з.");
        if (selected == 4 && !route.RaisedAlarm)
            panel.Add($"Поднятая тревога · в начале {AtlasRoute.AlarmCost} деления. За правителя +{AtlasRoute.AlarmShards} оск.");
        RouteRules(panel, route, 1);
        panel.Hint(Run.Rules.OneLife
            ? "3–5 — сменить путь или опасности. 2 — начать бой в Проломе. Esc — назад без боя."
            : "3–5 — сменить путь или опасности. 1–2 — выбрать ставку и начать бой. Esc — назад без боя.");
        return panel;
    }

    private void RouteRules(Panel panel, AtlasRoute route, int stage)
    {
        if (route.Direct)
        {
            if (stage == 1)
                panel.Add($"Прямой путь · после боя +{AtlasRoute.AlarmCost} деления тревоги. Вы пропустите второй отряд и его добычу.", Tone.Ember);
            panel.Add($"В Проломе у правителя +{AtlasRoute.DirectBreachPower}% силы после учёта тревоги.", Tone.Ember);
            if (City.Has(AtlasTalent.Recovery))
            {
                int max = session.Hero.Stats().Life;
                int gain = Math.Min(max - session.Hero.Health, max * AtlasRoute.DirectRecovery / 100);
                panel.Add(stage == 1 ? $"Перед боем с правителем +{AtlasRoute.DirectRecovery}% жизни."
                    : $"При входе +{gain} жизни ({AtlasRoute.DirectRecovery}%).", Tone.Green);
            }
            else panel.Add("Перед боем с правителем лечения нет.", Tone.Ember);
        }
        else if (stage < route.Battles)
        {
            panel.Add($"Обычный путь · после боя +{Atlas.Recovery}% жизни.", Tone.Teal);
            if (stage == 1 && City.Has(AtlasTalent.Guides)) panel.Add("После первого боя −1 деление тревоги.", Tone.Teal);
        }
        if (route.Siege) panel.Add("Осада · жизнь врагов ×1,2.", Tone.Ember);
        if (route.RaisedAlarm) panel.Add($"Поднятая тревога · старт {route.StartingAlarm}/{Atlas.MaxAlarm}.", Tone.Ember);
        if (route.Modified)
        {
            int gold = route.RulerGold(City.Has(AtlasTalent.Cartography));
            string extra = gold > 0 ? $" +{gold} з." : "";
            if (route.RulerShards > 0) extra += $" +{route.RulerShards} оск.";
            panel.Add($"За правителя ещё{extra}", Tone.Gold);
        }
        if (stage >= route.Battles) return;
        panel.Hint(AlarmRule);
        panel.Hint("Досрочный выход сохранит добычу. Печать и награду правителя вы не получите.");
    }

    private static string AlarmRule =>
        $"За каждый такт боя сверх {Atlas.Pace} тревога растёт на одно деление. Каждое даёт врагам +{Atlas.AlarmPower}% силы. Предел — {Atlas.MaxAlarm} деления.";
}

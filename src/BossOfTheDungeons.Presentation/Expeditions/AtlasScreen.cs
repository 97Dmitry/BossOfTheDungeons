namespace BossOfTheDungeons.Presentation.Expeditions;

internal sealed partial class AtlasScreen(Session session)
{
    private Campaign Run => session.Run;
    private Atlas City => Run.Atlas!;
    private Menu Menu => session.Menu;
    private static readonly District[] Districts = Enum.GetValues<District>();

    public static Page Refuge(Campaign run, Option[] options, Func<int, Panel> details, IReadOnlyList<Key> shortcuts) =>
        new($"Убежище · {Labels.Progress(run)}", options, details)
        {
            Tag = "АТЛАС ИЗНАНКИ",
            Header = RefugeHeader(run),
            Aside = _ => Illustrations.Camp(run.Hero),
            Shortcuts = shortcuts,
            Footer = "M план   F наборы   R книга   Esc назад"
        };

    private static Panel RefugeHeader(Campaign run)
    {
        var panel = new Panel
        {
            { $"{Labels.Wallet(run.Hero)} · Фляга {run.Hero.Flasks}/{Character.MaxFlasks}", Tone.Gold },
            { $"{Labels.Identity(run.Hero)} · Оберег: {Keepsakes.Describe(run.Hero.Keepsake).Name}", Tone.Teal,
                $"Оберег: {Keepsakes.Describe(run.Hero.Keepsake).Name}" }
        };
        if (run.Rules.OneLife) panel.Add($"Цель · {run.Rules.Goal}", Tone.Ember);
        return panel;
    }

    public static Panel Overview(Atlas city, bool oneLife = false)
    {
        var panel = new Panel();
        panel.Title(city.Complete ? "Изнанка покорена" : city.HeartOpen ? "Сердце города открыто" : "Соберите три разные печати");
        if (oneLife) panel.Add("Одна жизнь · только Пролом. Поражение завершит поход.", Tone.Ember);
        panel.Add($"Карта → 5 · Дерево Атласа · очки: {city.Points}", Tone.Teal);
        if (city.Complete)
            panel.Add($"Карта → 6 · Испытание {(city.TrialComplete ? "пройдено" : "открыто")}", Tone.Violet);
        if (city.Rank > 1) panel.Add(EnemyBonuses(city), Tone.Ember);
        if (city.Rank == Atlas.LastRank && !city.HeartOpen)
            panel.Hint($"Следующая печать: ещё +{Atlas.SealStep * (1 + city.Seals.Count)} п. п. к жизни и силе врагов.");
        foreach (var district in Districts)
        {
            bool lit = district == District.Heart ? city.HeartOpen : city.Seals.Contains(district);
            panel.Add($"{(lit ? "◆" : "◇")}  {Atlas.Describe(district).Name}", lit ? Tone.Teal : Tone.Dim);
        }
        panel.Space();
        panel.Add($"Кругов пройдено: {city.Crowns} · Тактов в круге: {city.CircleTurns}");
        if (city.UsedShortcut) panel.Add("В этом круге был прямой путь.", Tone.Ember);
        Records(panel, city);
        panel.Hint("На пути к правителю района вас ждут один или два отряда. После победы над каждым можно вернуться с добычей.");
        if (!oneLife)
        {
            panel.Hint("Если проиграете без молитвы о возврате, потеряете только добычу этой вылазки.");
            panel.Hint("За победу над Именником в Сердце города вы получите корону. Соберите три короны, чтобы покорить Изнанку.");
        }
        return panel;
    }

    private static void Records(Panel panel, Atlas city)
    {
        if (city.BestThird is int best) panel.Add($"III · Без сокращений · тактов {best}", Tone.Gold);
        if (city.BestDirectThird is int direct) panel.Add($"III · С сокращениями · тактов {direct}", Tone.Gold);
    }

    private static string EnemyBonuses(Atlas city) =>
        $"Враги: жизнь +{Atlas.EnemyLifeBonus(city.Rank, city.Seals.Count)}% · сила +{Atlas.EnemyPowerBonus(city.Rank, city.Seals.Count)}%";

    public void Map()
    {
        var options = Districts.Select(d => d == District.Heart
            ? new Option(Atlas.Describe(d).Name, City.HeartOpen ? "открыто" : $"{City.Seals.Count}/3",
                Tone.Violet, City.HeartOpen ? null : "Получите печати трёх разных районов.")
            : new Option(Atlas.Describe(d).Name, City.Seals.Contains(d) ? "◆" : "◇",
                City.Seals.Contains(d) ? Tone.Teal : Tone.Gold)).ToList();
        int tree = options.Count;
        options.Add(new("Дерево Атласа", Color: Tone.Teal));
        if (City.Complete) options.Add(new("Испытание", City.TrialComplete ? "пройдено" : "Пролом", Tone.Violet));
        Panel Details(int index)
        {
            if (index == tree) return TreeOverview();
            if (index > tree) return TrialOverview();
            var id = Districts[index];
            var district = Atlas.Describe(id);
            var charm = Keepsakes.From(id);
            var node = Keepsakes.Describe(charm);
            var panel = new Panel
            {
                { district.Effect, Tone.Paper },
                { id == District.Heart ? "Один бой · конец круга"
                    : City.Seals.Contains(id) ? "Печать получена · повтор ради добычи" : "Два или три боя · награда: печать", Tone.Teal }
            };
            panel.Space();
            panel.Add($"{(City.Unlocked.Contains(charm) ? "Открыт" : "Первый трофей")} · {node.Name}", Tone.Violet);
            panel.Add(node.Effect);
            var materials = Essence.All.Where(e => e.District == id).Select(e => e.Name).ToArray();
            if (materials.Length > 0) panel.Add("Эссенции: " + string.Join(" · ", materials), Tone.Copper);
            if (City.Rank == Atlas.LastRank)
            {
                panel.Add(EnemyBonuses(City), Tone.Ember);
                if (id != District.Heart && !City.Seals.Contains(id))
                    panel.Hint($"После победы над правителем у врагов: жизнь +{Atlas.EnemyLifeBonus(City.Rank, City.Seals.Count + 1)}% · сила +{Atlas.EnemyPowerBonus(City.Rank, City.Seals.Count + 1)}%.");
            }
            panel.Space();
            panel.Hint(Run.Rules.OneLife ? "Одна жизнь · только Пролом. Enter — осмотреть врагов."
                : "Enter — сравнить ставки и осмотреть противников. Бой начнётся только после выбора ставки.");
            return panel;
        }
        int selected = 0;
        while (!Menu.Exiting)
        {
            options[tree] = options[tree] with { Value = $"очки: {City.Points}" };
            selected = Menu.Choose(new Page($"Изнанка · {Labels.Progress(Run)}", options, Details)
            {
                Animated = true,
                Tag = $"ТАКТОВ В КРУГЕ  {City.CircleTurns}",
                Draw = view => AtlasMap.Draw(view, City, view.Choice < tree ? Districts[view.Choice] : null)
            }, selected);
            if (selected < 0) return;
            if (selected == tree) Tree();
            else if (selected > tree ? Trial() : Stakes(Districts[selected])) return;
        }
    }

    public bool Continue() => City.InTrial ? Trial() : Stakes(City.Active!.Value);

    private static string Amounts(Rewards prize) => $"{prize.Gold} з. · {prize.Shards} оск.";
    public static string AtRisk(Atlas city) =>
        $"Добыча вылазки: {Amounts(city.Cargo)} · вещи: {city.Cargo.Drops.Length}" +
        (city.Cargo.Trophies.IsEmpty ? "" : $" · страницы: {city.Cargo.Trophies.Length}") +
        (city.Cargo.Essences.IsEmpty ? "" : $" · эссенции: {city.Cargo.Essences.Length}");

    private bool Stakes(District district)
    {
        bool away = City.Active != null;
        var route = City.CurrentRoute;
        int selected = Run.Rules.OneLife ? 1 : 0;
        while (!Menu.Exiting)
        {
            AtlasRoute? plan = !away && route != default ? route : null;
            Decision.Venture[] orders = [new(district, false, plan), new(district, true, plan)];
            var rooms = orders.Select(Run.Scout).ToArray();
            var options = rooms.Select((room, i) => room == null
                ? new Option("Дозор", Blocked: "Одна жизнь · только Пролом.")
                : new Option(i == 0 ? "Дозор" : "Пролом", $"угроз: {room.Hazards.Count}",
                    i == 0 ? Tone.Teal : Tone.Ember)).ToList();
            if (away) AddRest(options);
            else if (district != District.Heart) AddRouteOptions(options, route);
            var next = rooms[1]!;
            var visit = next.Visit!;
            var header = ExpeditionHeader(visit);
            if (district != District.Heart)
                header.Add(visit.Ruler ? $"Правитель · {Ruler(district)}"
                    : away ? $"Второй отряд · {next.Enemies[0].Name}" : Itinerary(route, district), Tone.Copper);
            Panel Details(int i)
            {
                if (i >= 2) return away ? RestDetails(i - 2) : RouteDetails(route, i);
                return rooms[i] is { } room ? Preview(room)
                    : new Panel { "Поражение завершит поход. Выберите Пролом или вернитесь без боя." };
            }
            var page = new Page($"{Labels.Encounter(next)} · Ставка", options, Details)
            {
                Tag = $"КРУГ  {City.Rank}",
                Header = header,
                Aside = i => i < 2 && rooms[i] is { } room ? Illustrations.Target(room.Enemies[0]) : Illustrations.Camp(session.Hero)
            };
            selected = Menu.Choose(page, selected);
            if (selected < 0) return false;
            if (selected < 2)
            {
                if (Enter(orders[selected])) return true;
            }
            else if (away)
            {
                if (Rest(selected - 2)) return true;
            }
            else route = selected switch
            {
                2 => route with { Direct = !route.Direct },
                3 => route with { Siege = !route.Siege },
                _ => route with { RaisedAlarm = !route.RaisedAlarm }
            };
        }
        return false;
    }

    private bool Enter(Decision order)
    {
        if (order is Decision.Encounter entry)
        {
            if (!PrayerScreen.Enter(session, entry)) return false;
            if (Run.LastReturned) return true;
        }
        else if (!session.Play(order)) return false;
        if (City.LastReturn is { } result) Returned(result);
        return true;
    }

    private Panel ExpeditionHeader(Crossing visit)
    {
        var header = new Panel();
        if (City.Active != null)
            header.Add(AtRisk(City), Tone.Gold, $"Добыча вылазки: {Amounts(City.Cargo)}");
        int stages = visit.Trial ? Districts.Length : visit.District == District.Heart ? 1 : visit.Route.Battles;
        string trail = CampPlan.Trail(1, stages, visit.Stage);
        string alarm = $"Тревога {visit.Alarm}/{Atlas.MaxAlarm}";
        int bonus = visit.Alarm * Atlas.AlarmPower;
        header.Add($"{alarm} · сила врагов +{bonus}% · {trail}",
            visit.Alarm > 0 ? Tone.Red : Tone.Dim, $"{alarm} · сила +{bonus}% · {trail}");
        header.Add($"Жизнь {session.Hero.Health}/{session.Hero.Stats().Life} · Фляга {session.Hero.Flasks}/{Character.MaxFlasks}",
            Tone.Teal);
        return header;
    }

    private void AddRest(List<Option> options)
    {
        options.Add(new("Забрать добычу", Color: Tone.Gold));
        options.Add(new("Осмотреть добычу", $"{City.Cargo.Drops.Length + City.Cargo.Trophies.Length + City.Cargo.Essences.Length}"));
        options.Add(new("Разбор боя"));
        if (session.Hero.CanSwitchSkills) options.Add(new("Сменить набор", SkillSets.Name(session.Hero.ActiveSet)));
    }

    private bool Rest(int action)
    {
        switch (action)
        {
            case 0:
                string question = City.InTrial ? "Вы заберёте добычу. В следующий раз испытание придётся начать заново."
                    : "Вы заберёте добычу, но не получите новую печать и награду правителя.";
                if (!Menu.Confirm("Завершить вылазку", new Panel { AtRisk(City), question }, "Вернуться")) break;
                return Enter(new Decision.Extract());
            case 1: Cargo(City.Cargo); break;
            case 2: Chronicle.OpenCurrent(Run, Menu); break;
            case 3: SkillSets.Open(session); break;
        }
        return false;
    }

    private Panel Preview(Dungeon room)
    {
        var visit = room.Visit!;
        var prize = visit.Prize;
        var main = prize.Drops[0];
        var panel = new Panel
        {
            { $"За бой: {Amounts(prize)} · {(visit.Peril ? "Пролом" : "Дозор")}", Tone.Gold },
            { main.Name, GearInfo.Color(main) },
            { visit.Peril ? $"Волна −{Crossing.WaveDamage(session.Hero.Stats().Life)} каждый {Crossing.WaveInterval}-й такт" : "У вещи 3 свойства", visit.Peril ? Tone.Ember : Tone.Dim }
        };
        if (PrayerScreen.Unlocked(Run)) PrayerScreen.Stock(panel, session.Hero);
        foreach (var extra in prize.Drops.Skip(1)) panel.Add($"+ {extra.Name}", GearInfo.Color(extra));
        if (visit.Peril)
        {
            panel.Add("Чтобы погасить волну, защититесь или сорвите приём врага в такт волны.", Tone.Teal);
            panel.Hint("Ещё одна угроза · у вещи 4 свойства");
            if (visit.Trial && !visit.Final) panel.Hint("Без уникальных вещей, страниц и эссенций.");
        }
        foreach (var page in prize.Trophies) panel.Add($"Приём: {Skill.Get(page).Name}", Tone.Violet);
        EssenceScreen.Drops(panel, prize);
        if (visit.Trial) TrialDetails(panel, visit);
        else if (visit.District != District.Heart) RouteRules(panel, visit.Route, visit.Stage);
        if (visit.Final)
            panel.Add(Run.Rules.OneLife && visit.District == District.Heart ? "Победа принесёт корону и завершит поход."
                : "После победы вы вернётесь в убежище с добычей.", Tone.Teal);
        panel.Add(Run.Rules.OneLife ? "Одна жизнь · поражение завершит поход."
            : session.Hero.Count(Prayer.Return) > 0 ? "Если проиграете без молитвы о возврате, потеряете добычу вылазки."
            : "Если проиграете, потеряете всю добычу вылазки.", Tone.Red);
        panel.Space();
        CampScreen.AppendThreats(panel, session.Hero, room);
        foreach (var item in prize.Drops)
        {
            panel.Space();
            panel.AddRange(GearInfo.Describe(item));
        }
        return panel;
    }

    private Panel RestDetails(int index)
    {
        var panel = new Panel();
        if (index == 3) return CharacterSheet.Skills(session.Hero);
        if (index == 2)
        {
            panel.Title("Последний бой");
            if (Run.LastReturned) panel.Add("Возврат · потрачена одна молитва", Tone.Violet);
            if (Run.LastTurn is { } turn)
            {
                if (!Run.LastReturned)
                    PrayerScreen.Status(panel, turn.Next.Prayer, turn.Next.PrayerTriggered, turn.Next.Over);
                BattleLog.Append(panel, turn);
            }
            panel.Hint("Enter — проверить каждый ход.");
            return panel;
        }
        panel.Title(index != 0 ? "Добычу ещё можно потерять"
            : City.InTrial ? "Прогресс испытания сбросится" : "Возвращение без новой печати");
        foreach (var item in City.Cargo.Drops) panel.Add(item.Name, GearInfo.Color(item));
        foreach (var id in City.Cargo.Trophies) panel.Add($"Страница: {Skill.Get(id).Name}", Tone.Violet);
        EssenceScreen.Drops(panel, City.Cargo);
        panel.Hint("В убежище вещи попадут в сумку. Вы восстановите всю жизнь и все заряды фляги.");
        return panel;
    }

    private void Cargo(Rewards cargo)
    {
        int items = cargo.Drops.Length;
        var options = cargo.Drops.Select(item => new Option(item.Name, Color: GearInfo.Color(item))).ToList();
        options.AddRange(cargo.Trophies.Select(id => new Option(Skill.Get(id).Name, "страница", Tone.Violet)));
        int materials = options.Count;
        var essences = cargo.Essences.Select(type => Essence.All.Single(e => e.Type == type)).ToArray();
        options.AddRange(essences.Select(e => new Option(e.Name, "эссенция", Tone.Copper)));
        Panel Details(int i)
        {
            if (i < items) return GearInfo.Describe(cargo.Drops[i]);
            if (i >= materials)
            {
                var material = essences[i - materials];
                return new Panel
                {
                    { $"Эссенция «{material.Name}» · {Bestiary.Get(material.Source).Name}", Tone.Copper },
                    "В убежище вы сможете потратить её на перековку или закалку.",
                    $"В убежище: {session.Hero.EssenceCount(material.Type)}"
                };
            }
            var id = cargo.Trophies[i - items];
            var panel = new Panel();
            var hero = session.Hero;
            SkillInfo.Append(panel, hero, SkillPlan.Preview(hero, hero.Stats(), id, [], Facet.None), []);
            if (!hero.Knows(id)) panel.Hint("Умение откроется при возвращении с добычей.");
            return panel;
        }
        Menu.Choose(new Page($"Добыча вылазки · {Amounts(cargo)}", options, Details)
        {
            Aside = i => i < items ? Illustrations.Gear(cargo.Drops[i])
                : i < materials ? SkillScene.Portrait(cargo.Trophies[i - items]) : null
        });
    }

    public void Carry()
    {
        var choices = Enum.GetValues<Keepsake>();
        var options = choices.Select(id =>
        {
            bool unlocked = id == Keepsake.None || City.Unlocked.Contains(id);
            bool active = id == session.Hero.Keepsake;
            return new Option(Keepsakes.Describe(id).Name, active ? "надет" : unlocked ? "" : "закрыт",
                active ? Tone.Teal : Tone.Violet, active ? "Уже выбран." : unlocked ? null : "Победите правителя района.");
        }).ToArray();
        Panel Details(int i)
        {
            var id = choices[i];
            var charm = Keepsakes.Describe(id);
            var panel = new Panel { { charm.Name, Tone.Violet }, charm.Effect };
            if (id != Keepsake.None)
                panel.Hint("Район: " + Atlas.Describe(Districts.Single(d => Keepsakes.From(d) == id)).Name);
            panel.Hint("Можно носить один оберег. В убежище его можно сменить бесплатно.");
            return panel;
        }
        int selected = Menu.Choose(new Page("Оберег Изнанки", options, Details));
        if (selected >= 0) session.Play(new Decision.Carry(choices[selected]));
    }

    public void Returned(ReturnTrip trip)
    {
        if (Run.State is CampaignState.Fallen or CampaignState.Victory) return;
        bool lost = trip.Kind == ReturnKind.Lost;
        string title = trip.Kind switch
        {
            ReturnKind.TrialWon => "Испытание пройдено",
            ReturnKind.Lost => "Поражение · Возвращение",
            ReturnKind.Crowned when City.Complete => "Изнанка покорена",
            ReturnKind.Crowned => "Сердце замолчало",
            ReturnKind.Conquered => "Район пройден",
            _ => "Добыча доставлена"
        };
        var panel = new Panel
        {
            { $"{trip.Visit.Name} · Круг {trip.Visit.Rank} · Тактов: {trip.Rounds}", Tone.Copper },
            { $"{(lost ? "Потеряно" : "Получено")}: {Amounts(trip.Cargo)}", lost ? Tone.Red : Tone.Gold }
        };
        if (trip.Kind != ReturnKind.Extracted && Run.LastTurn?.Next is { } last)
            PrayerScreen.Status(panel, last.Prayer, last.PrayerTriggered, last.Over);
        foreach (var item in trip.Cargo.Drops) panel.Add(item.Name, lost ? Tone.Dim : GearInfo.Color(item));
        foreach (var skill in trip.Cargo.Trophies)
            panel.Add($"{(lost ? "Утрачена страница" : "Новый приём")}: {Skill.Get(skill).Name}", lost ? Tone.Dim : Tone.Violet);
        EssenceScreen.Drops(panel, trip.Cargo, lost);
        if (trip.Unlocked != Keepsake.None) panel.Add($"Оберег: {Keepsakes.Describe(trip.Unlocked).Name}", Tone.Violet);
        if (trip.Kind == ReturnKind.Conquered)
        {
            panel.Add(City.HeartOpen ? "Сердце города открыто." : $"Печати районов: {City.Seals.Count}/3", Tone.Teal);
            if (trip.Unlocked != Keepsake.None) panel.Add($"Дерево Атласа +1 · свободно: {City.Points}", Tone.Teal);
        }
        if (trip.Kind == ReturnKind.Crowned)
        {
            panel.Title($"Кругов пройдено: {City.Crowns}");
            Records(panel, City);
            panel.Add(City.Complete ? "Карта → 6 · Испытание четырёх правителей."
                : $"Печати погасли. Открыт круг {City.Rank}. Враги станут сильнее.");
        }
        if (trip.Visit.Trial)
            panel.Add(trip.Kind == ReturnKind.TrialWon ? "Отметка за четырёх правителей получена."
                : "В следующий раз придётся заново победить всех четырёх правителей.");
        if (lost) panel.Add("Вы потеряли только добычу вылазки. Герой и печати остались у вас.");
        panel.Hint("Жизнь и заряды фляги восстановлены.");
        var options = new List<Option> { new("Убежище", Color: Tone.Teal), new("Разбор боя") };
        if (lost) options.Add(new("Причина поражения", Color: Tone.Gold));
        else options.Add(new("Осмотреть добычу"));
        while (!Menu.Exiting)
        {
            int selected = Menu.Choose(new Page(title, options, _ => panel) { Tag = Labels.Progress(Run) });
            if (selected <= 0) return;
            if (selected == 1) Chronicle.OpenCurrent(Run, Menu);
            else if (lost) DefeatScreen.Open(new BattleReview(Run, Run.Depth), Menu, Run);
            else Cargo(trip.Cargo);
        }
    }
}

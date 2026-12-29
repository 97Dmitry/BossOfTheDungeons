namespace BossOfTheDungeons.GUI;

internal sealed class AtlasScreen(Session session)
{
    private Campaign Run => session.Run;
    private Atlas City => Run.Atlas!;
    private Menu Menu => session.Menu;
    private static readonly District[] Districts = Enum.GetValues<District>();

    public static Page Refuge(Campaign run, Option[] options, Func<int, Panel> details) =>
        new($"Убежище · {Labels.Progress(run)}", options, details)
        {
            Tag = "АТЛАС ИЗНАНКИ",
            Header = new Panel
            {
                { $"{Labels.Wallet(run.Hero)} · Фляга {run.Hero.Flasks}/{Character.MaxFlasks}", Tone.Gold },
                { $"{Labels.Identity(run.Hero)} · Оберег: {Keepsakes.Describe(run.Hero.Keepsake).Name}", Tone.Teal,
                    $"Оберег: {Keepsakes.Describe(run.Hero.Keepsake).Name}" }
            },
            Aside = _ => Illustrations.Camp(run.Hero),
            Shortcuts = run.Hero.CanSwitchSkills ? [Key.F] : []
        };

    public static Panel Overview(Atlas city)
    {
        var panel = new Panel();
        panel.Title(city.Complete ? "Изнанка покорена" : city.HeartOpen ? "Сердце города открыто" : "Соберите три разные печати");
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
        if (city.BestThird is int best) panel.Add($"Рекорд третьего круга: {best} тактов", Tone.Gold);
        panel.Hint("Два отряда, затем хозяин. После каждого отряда можно вернуться с добычей. Поражение лишит только добычи этой вылазки.");
        panel.Hint("В Сердце ждёт один бой с Именником. Победите трижды, чтобы покорить Изнанку.");
        return panel;
    }

    private static string EnemyBonuses(Atlas city) =>
        $"Враги: жизнь +{Atlas.EnemyLifeBonus(city.Rank, city.Seals.Count)}% · сила +{Atlas.EnemyPowerBonus(city.Rank, city.Seals.Count)}%";

    public void Map()
    {
        var options = Districts.Select(d => d == District.Heart
            ? new Option(Atlas.Describe(d).Name, City.HeartOpen ? "открыто" : $"{City.Seals.Count}/3",
                Tone.Violet, City.HeartOpen ? null : "Получите печати трёх разных районов.")
            : new Option(Atlas.Describe(d).Name, City.Seals.Contains(d) ? "◆" : "◇",
                City.Seals.Contains(d) ? Tone.Teal : Tone.Gold)).ToArray();
        Panel Details(int index)
        {
            var id = Districts[index];
            var district = Atlas.Describe(id);
            var charm = Keepsakes.From(id);
            var node = Keepsakes.Describe(charm);
            var panel = new Panel
            {
                { district.Effect, Tone.Paper },
                { id == District.Heart ? "Один бой · конец круга"
                    : City.Seals.Contains(id) ? "Печать получена · повтор за добычей" : "Три боя · награда за район: печать", Tone.Teal }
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
                    panel.Hint($"После победы над хозяином: жизнь +{Atlas.EnemyLifeBonus(City.Rank, City.Seals.Count + 1)}% · сила +{Atlas.EnemyPowerBonus(City.Rank, City.Seals.Count + 1)}%.");
            }
            panel.Space();
            panel.Hint("Enter — сравнить ставки и осмотреть противников. До выбора ставки бой не начнётся.");
            return panel;
        }
        int selected = 0;
        while (!Menu.Exiting)
        {
            selected = Menu.Choose(new Page($"Изнанка · {Labels.Progress(Run)}", options, Details)
            {
                Animated = true,
                Tag = $"ТАКТОВ В КРУГЕ  {City.CircleTurns}",
                Draw = view => AtlasMap.Draw(view, City, Districts[view.Choice])
            }, selected);
            if (selected < 0 || Stakes(Districts[selected])) return;
        }
    }

    public bool Continue() => Stakes(City.Active!.Value);

    private static string Amounts(Rewards prize) => $"{prize.Gold} з. · {prize.Shards} оск.";
    public static string AtRisk(Atlas city) =>
        $"Добыча вылазки: {Amounts(city.Cargo)} · вещи: {city.Cargo.Drops.Length}" +
        (city.Cargo.Trophies.IsEmpty ? "" : $" · страницы: {city.Cargo.Trophies.Length}") +
        (city.Cargo.Essences.IsEmpty ? "" : $" · эссенции: {city.Cargo.Essences.Length}");

    private bool Stakes(District district)
    {
        bool away = City.Active != null;
        int selected = 0;
        while (!Menu.Exiting)
        {
            Decision.Venture[] orders = [new(district, false), new(district, true)];
            var rooms = orders.Select(o => Run.Scout(o)!).ToArray();
            var options = rooms.Select((room, i) => new Option(i == 0 ? "Дозор" : "Пролом",
                $"угроз: {room.Hazards.Count}", i == 0 ? Tone.Teal : Tone.Ember)).ToList();
            if (away)
            {
                options.Add(new("Забрать добычу", Color: Tone.Gold));
                options.Add(new("Осмотреть добычу", $"{City.Cargo.Drops.Length + City.Cargo.Trophies.Length + City.Cargo.Essences.Length}"));
                options.Add(new("Разобрать бой"));
                if (session.Hero.CanSwitchSkills) options.Add(new("Сменить набор", SkillSets.Name(session.Hero.ActiveSet)));
            }
            var header = new Panel();
            if (away) header.Title(AtRisk(City));
            header.Add($"Тревога {City.Alarm}/{Atlas.MaxAlarm} · сила врагов +{City.Alarm * Atlas.AlarmPower}%",
                City.Alarm > 0 ? Tone.Red : Tone.Dim);
            header.Add($"Жизнь {session.Hero.Health}/{session.Hero.Stats().Life} · Фляга {session.Hero.Flasks}/{Character.MaxFlasks}",
                Tone.Teal);
            var page = new Page($"{Labels.Encounter(rooms[0])} · Ставка", options, index =>
                index < 2 ? Preview(rooms[index]) : RestDetails(index))
            {
                Tag = $"КРУГ  {City.Rank}",
                Header = header,
                Aside = i => i < 2 ? Illustrations.Target(rooms[i].Enemies[0]) : Illustrations.Camp(session.Hero)
            };
            selected = Menu.Choose(page, selected);
            switch (selected)
            {
                case 0 or 1:
                    if (!session.Play(orders[selected])) return false;
                    if (City.LastReturn is { } result) Returned(result);
                    return true;
                case 2:
                    if (Menu.Confirm("Прервать экспедицию", new Panel { AtRisk(City), "Забрать всё и вернуться без новой печати?" }, "Вернуться"))
                    {
                        if (!session.Play(new Decision.Extract())) break;
                        Returned(City.LastReturn!);
                        return true;
                    }
                    break;
                case 3: Cargo(City.Cargo); break;
                case 4: Chronicle.OpenCurrent(Run, Menu); break;
                case 5: SkillSets.Open(session); break;
                default: return false;
            }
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
            { $"За бой: {Amounts(prize)}", Tone.Gold },
            { main.Name, GearInfo.Color(main) },
            { visit.Peril ? $"Волна −{Crossing.WaveDamage(session.Hero.Stats().Life)} каждый {Crossing.WaveInterval}-й такт" : "Обычный риск · 3 свойства", visit.Peril ? Tone.Ember : Tone.Dim }
        };
        foreach (var extra in prize.Drops.Skip(1)) panel.Add($"+ {extra.Name}", GearInfo.Color(extra));
        if (visit.Peril)
        {
            panel.Add("Волну гасят активная защита или успешный срыв в этом такте.", Tone.Teal);
            panel.Hint("Лишняя угроза · 4 свойства");
        }
        foreach (var page in prize.Trophies) panel.Add($"Приём: {Skill.Get(page).Name}", Tone.Violet);
        EssenceScreen.Drops(panel, prize);
        panel.Add(visit.Final ? "Победа вернёт вас с добычей."
            : $"После победы +{Atlas.Recovery}% жизни. Каждый такт сверх {Atlas.Pace} даст +{Atlas.AlarmPower}% к силе следующих врагов.", Tone.Teal);
        panel.Add("Поражение: потеря всей добычи вылазки.", Tone.Red);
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
        if (index == 5) return CharacterSheet.Skills(session.Hero);
        if (index == 4)
        {
            panel.Title("Последний бой");
            if (Run.LastTurn is { } turn) BattleLog.Append(panel, turn);
            panel.Hint("Enter — проверить каждый ход.");
            return panel;
        }
        panel.Title(index == 2 ? "Возвращение без новой печати" : "Добыча пока под риском");
        foreach (var item in City.Cargo.Drops) panel.Add(item.Name, GearInfo.Color(item));
        foreach (var id in City.Cargo.Trophies) panel.Add($"Страница: {Skill.Get(id).Name}", Tone.Violet);
        EssenceScreen.Drops(panel, City.Cargo);
        panel.Hint("При возвращении вещи попадут в сумку, жизнь и фляга восстановятся полностью.");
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
                    "После возвращения доступна для перековки и закалки в кузне.",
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
                active ? Tone.Teal : Tone.Violet, active ? "Уже выбран." : unlocked ? null : "Победите хозяина района.");
        }).ToArray();
        Panel Details(int i)
        {
            var id = choices[i];
            var charm = Keepsakes.Describe(id);
            var panel = new Panel { { charm.Name, Tone.Violet }, charm.Effect };
            if (id != Keepsake.None)
                panel.Hint("Район: " + Atlas.Describe(Districts.Single(d => Keepsakes.From(d) == id)).Name);
            panel.Hint("Можно носить один оберег. Смена в убежище бесплатна.");
            return panel;
        }
        int selected = Menu.Choose(new Page("Оберег Изнанки", options, Details));
        if (selected >= 0) session.Play(new Decision.Carry(choices[selected]));
    }

    public void Returned(ReturnTrip trip)
    {
        bool lost = trip.Kind == ReturnKind.Lost;
        string title = trip.Kind switch
        {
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
        foreach (var item in trip.Cargo.Drops) panel.Add(item.Name, lost ? Tone.Dim : GearInfo.Color(item));
        foreach (var skill in trip.Cargo.Trophies)
            panel.Add($"{(lost ? "Утрачена страница" : "Новый приём")}: {Skill.Get(skill).Name}", lost ? Tone.Dim : Tone.Violet);
        EssenceScreen.Drops(panel, trip.Cargo, lost);
        if (trip.Unlocked != Keepsake.None) panel.Add($"Оберег: {Keepsakes.Describe(trip.Unlocked).Name}", Tone.Violet);
        if (trip.Kind == ReturnKind.Conquered)
            panel.Add(City.HeartOpen ? "Сердце города открыто." : $"Печати районов: {City.Seals.Count}/3", Tone.Teal);
        if (trip.Kind == ReturnKind.Crowned)
        {
            panel.Title($"Кругов пройдено: {City.Crowns}");
            panel.Add(City.Complete ? $"Рекорд на третьем круге: {City.BestThird} тактов. Улучшите время или соберите недостающие приёмы."
                : $"Печати погасли. Открыт круг {City.Rank}. Враги станут сильнее.");
        }
        if (lost) panel.Add("Герой и печати сохранены. Утрачена только добыча вылазки.");
        panel.Hint("Жизнь и фляга восстановлены.");
        var options = new List<Option> { new("Убежище", Color: Tone.Teal), new("Разобрать бой") };
        if (lost) options.Add(new("Причина поражения", Color: Tone.Gold));
        else options.Add(new("Осмотреть добычу"));
        while (!Menu.Exiting)
        {
            int selected = Menu.Choose(new Page(title, options, _ => panel) { Tag = Labels.Progress(Run) });
            if (selected <= 0) return;
            if (selected == 1) Chronicle.OpenCurrent(Run, Menu);
            else if (lost) DefeatScreen.Open(new BattleReview(Run, Run.Depth), Menu);
            else Cargo(trip.Cargo);
        }
    }
}

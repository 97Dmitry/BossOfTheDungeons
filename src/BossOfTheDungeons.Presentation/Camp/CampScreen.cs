namespace BossOfTheDungeons.Presentation.Camp;

internal sealed class CampScreen(Session session)
{
    private Campaign Run => session.Run;
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;
    private int _route;
    private bool _plan;

    public bool Open()
    {
        int selected = 0;
        var items = new GearScreen(session);
        var talents = new TalentScreen(session);
        while (Run.State == CampaignState.Camp && Run.DecisionsLeft > 0 && !session.Finished && !Menu.Exiting)
        {
            var routes = Run.Atlas == null ? Run.Routes : [];
            var (index, key) = Menu.Select(Build, selected, (i, delta) =>
            {
                if (i == 0 && routes.Length > 0) _route = (_route + delta + routes.Length) % routes.Length;
            });
            if (key == Key.Back && _plan)
            {
                _plan = false;
                continue;
            }
            selected = index;
            if (key == Key.M)
            {
                _plan = !_plan;
                continue;
            }
            if (key == Key.N || key == Key.Pick && selected == 10)
            {
                NameScreen.Open(session);
                continue;
            }
            if (key == Key.X && Run.Cache is { } cache)
            {
                CacheScreen.Open(session, cache);
                continue;
            }
            if (key == Key.X && Run.Trade is { } trade)
            {
                TradeScreen.Open(session, trade);
                continue;
            }
            if (key == Key.R || key == Key.Pick && selected == 9)
            {
                session.Encyclopedia();
                continue;
            }
            if (key == Key.F)
            {
                SkillSets.Open(session);
                continue;
            }
            if (key == Key.C)
            {
                ContractScreen.Open(session);
                continue;
            }
            if (key == Key.E)
            {
                if (selected == 0) Enter(routes[_route]);
                continue;
            }
            switch (selected)
            {
                case 0 when Run.Atlas != null: new AtlasScreen(session).Map(); break;
                case 0: Scout(); break;
                case 1: new SkillScreen(session).Open(); break;
                case 2: talents.Open(); break;
                case 3: items.Bag(); break;
                case 4: items.Equipment(); break;
                case 5: items.Shop(); break;
                case 6 when Run.Atlas != null: new AtlasScreen(session).Carry(); break;
                case 6: session.Play(new Decision.Rest()); break;
                case 7 when _plan: Chronicle.Open(Run, Menu); break;
                case 7:
                    var entries = new List<Option> { new("Назад") };
                    if (Run.Cleared > 0) entries.Add(new("Разбор боёв", Color: Tone.Teal));
                    if (Menu.Choose(new Page("Характеристики", entries, _ => Profile())) == 1)
                        Chronicle.Open(Run, Menu);
                    break;
                case 8: Gifts(talents); break;
                default: return false;
            }
        }
        return true;
    }

    internal Page Build()
    {
        var bag = Hero.Inventory.Bag;
        var equipped = Hero.Inventory.Equipped;
        var path = Talents.Describe(Hero.Path);
        var room = Run.Atlas == null ? Run.Scout(Run.Routes[_route]) : null;
        var story = Run.Story;
        bool locked = Run.Cleared < Dungeon.BossInterval;
        string? rest = Hero.Health == Hero.Stats().Life ? "Жизнь уже восстановлена."
            : Hero.Gold < Run.RestPrice ? "Не хватает золота." : null;
        Option[] options =
        [
            Run.Atlas == null ? new("Следующий бой", Labels.Floor(Run.DisplayDepth), Tone.Gold)
                : new("Карта Изнанки", $"{Run.Atlas.Seals.Count}/3", Tone.Gold),
            new("Умения и связи", Hero.CanSwitchSkills ? SkillSets.Name(Hero.ActiveSet) : $"{Hero.Skills.Count}/{Hero.SkillSlots}"),
            new("Таланты", Hero.Points > 0 ? $"+{Hero.Points}" : "", Hero.Points > 0 ? Tone.Teal : Tone.Paper),
            new("Сумка и кузня", $"{bag.Count}"),
            new("Снаряжение", $"{equipped.Count}/10"),
            new("Лавка", PrayerScreen.Unlocked(Run) ? "молитвы" : "вещи и умения"),
            Run.Atlas == null ? new("Отдых", $"{Run.RestPrice} з.", Tone.Green, rest)
                : new("Оберег", Hero.Keepsake == Keepsake.None ? "—" : Keepsakes.Describe(Hero.Keepsake).Name, Tone.Violet),
            new("Персонаж"),
            new("Дары хранителей", locked ? $"этаж {Dungeon.BossInterval}" : PathScreen.Available(Hero) != null ? "◆" : "✓",
                Tone.Violet, locked ? path.Effect : null),
            new("Энциклопедия", "R", Tone.Copper)
        ];
        if (story.Length != 0) options = [.. options, new(NameScreen.Title, "N", Tone.Teal)];
        Panel Describe(int choice)
        {
            var panel = new Panel();
            switch (choice)
            {
                case 0: return room == null ? AtlasScreen.Overview(Run.Atlas!, Run.Rules.OneLife) : NextHall(room, story);
                case 1:
                    panel = CharacterSheet.Skills(Hero);
                    if (Hero.CanSwitchSkills) panel.Insert(0, new Line("F — сравнить и сменить набор.", Tone.Copper));
                    panel.Space();
                    panel.Hint("Enter — сменить умение или поддержку.");
                    break;
                case 2:
                    TalentScreen.Summary(panel, Hero);
                    break;
                case 3:
                    panel.Title("Последние находки");
                    foreach (var item in bag.Reverse().Take(6))
                        panel.Add($"{item.Name}  ·  ур. {item.Level}", GearInfo.Color(item));
                    panel.Space();
                    panel.Hint("Примеряйте находки, меняйте их свойства в кузне, продавайте или разбирайте вещи на осколки.");
                    if (Run.Depth >= Essence.FirstFloor) EssenceScreen.Stock(panel, Hero);
                    break;
                case 4:
                    panel.Title("На герое");
                    foreach (var slot in Enum.GetValues<Slot>())
                    {
                        var item = equipped.GetValueOrDefault(slot);
                        panel.Add($"{Labels.SlotName(slot),-12} {item?.Name ?? "·"}",
                            item == null ? Tone.Dim : GearInfo.Color(item));
                    }
                    panel.Space();
                    panel.Hint("Выберите место, чтобы примерить подходящие вещи из сумки. Для ковки или продажи снимите предмет.");
                    break;
                case 5:
                    panel.Title("Лавка у спуска");
                    if (PrayerScreen.Unlocked(Run)) PrayerScreen.Stock(panel, Hero);
                    panel.Add($"Все обычные умения · по {Domain.Trading.Shop.SkillPrice} з.", Tone.Teal);
                    foreach (var item in Run.Shop.Products)
                        panel.Add($"{item.Name}  ·  {item.Price} з.", GearInfo.Color(item));
                    panel.Space();
                    panel.Hint(Run.Atlas == null ? "После боя в лавке появятся новые товары. Продавайте вещи из сумки."
                        : "После возвращения в лавке появятся новые товары. Продавайте вещи из сумки.");
                    break;
                case 6 when Run.Atlas != null:
                    var charm = Keepsakes.Describe(Hero.Keepsake);
                    panel.Title(charm.Name);
                    panel.Add(charm.Effect);
                    panel.Hint("За победу над правителем вы получите его оберег. Сменить оберег можно в убежище.");
                    break;
                case 6:
                    int life = Hero.Stats().Life;
                    panel.Title("У костра");
                    panel.Add($"Жизнь {Hero.Health} → {Math.Min(Hero.Health + life / 2, life)} из {life}", Tone.Green);
                    panel.Add($"Отдых восстановит до 50% жизни за {Run.RestPrice} золота.");
                    panel.Hint(Run.Rules.NoFlask ? "В испытании без фляги отдых разрешён." : "Фляга заряжается за убийства.");
                    break;
                case 7 when _plan:
                    panel.Title("Хранитель хроники");
                    panel.Add($"Боёв в походе · {Run.Encounters.Count}. Enter — открыть разбор.");
                    panel.Hint("Здесь хранятся и бои, из которых вас вернула молитва.");
                    break;
                case 7: return Profile();
                case 8:
                    panel = Specialization();
                    panel.Space();
                    if (Run.Rules.NoFlask)
                    {
                        panel.Hint("В испытании «Без фляги» пить нельзя.");
                        break;
                    }
                    panel.Title($"Фляга · {Infusions.Describe(Hero.Infusion).Name}");
                    panel.Add(Labels.Flask(Hero, Hero.Infusion));
                    panel.Hint("Каждый хранитель открывает один настой. Менять их можно в лагере бесплатно.");
                    break;
                case 9:
                    panel.Title("Энциклопедия");
                    panel.Hint("R — посмотреть открытия. Поход останется без изменений.");
                    break;
                case 10: return NameScreen.Preview(story[^1]);
            }
            return panel;
        }
        var shortcuts = new List<Key> { Key.M, Key.R };
        if (story.Length != 0) shortcuts.Add(Key.N);
        if (room != null) shortcuts.Add(Key.E);
        if (Run.OffersContracts || Run.Contract != null) shortcuts.Add(Key.C);
        if (Hero.CanSwitchSkills) shortcuts.Add(Key.F);
        if (Run.Cache != null || Run.Trade != null) shortcuts.Add(Key.X);
        if (_plan) return CampPlan.Build(Run, room, options, Describe, shortcuts);
        if (room == null) return AtlasScreen.Refuge(Run, options, Describe, shortcuts);
        var entrance = Battle.Begin(Hero, room);
        string camp = Run.Rules.HasGoal ? $"Лагерь · {Run.Rules.Name}" : Run.EnteredEcho ? "Лагерь · Эхо" : "Лагерь";
        return new Page($"{camp} · {Labels.Progress(Run)}", options, Describe)
        {
            CompactTitle = Run.Rules.HasGoal ? camp : null,
            Draw = layout => CampScene.Draw(layout, Run, entrance, story),
            Animated = true,
            Shortcuts = shortcuts,
            Tag = Dungeon.Region(Run.DisplayDepth)
        };
    }

    private Panel Specialization()
    {
        var panel = new Panel();
        panel.Title("Подкласс");
        if (Hero.Path != Ascendancy.None)
        {
            var path = Talents.Describe(Hero.Path);
            PathScreen.Append(panel, Hero, false);
            panel.Hint("Enter — три ветви развития и сброс очков.");
            panel.Add($"{path.Name} · {path.Effect}", Tone.Violet);
            TalentScreen.AppendPathItem(panel, Hero.Path);
            return panel;
        }
        foreach (var id in Talents.Paths(Hero.Class))
        {
            var node = Talents.Describe(id);
            panel.Add($"{node.Name} · {node.Effect}");
        }
        panel.Hint("Изучите все три ветви. Сменить подкласс после выбора нельзя.");
        return panel;
    }

    private void Gifts(TalentScreen talents)
    {
        var recipes = Enum.GetValues<Infusion>();
        int selected = 0;
        while (!Menu.Exiting)
        {
            var options = new List<Option>
            {
                new(Hero.Path == Ascendancy.None ? "Подкласс" : "Таланты подкласса",
                    PathScreen.Available(Hero) != null ? "◆" : "✓", Tone.Violet)
            };
            foreach (var id in recipes)
            {
                int depth = Infusions.Unlock(id);
                bool locked = Run.Cleared < depth;
                bool current = Hero.Infusion == id;
                options.Add(new(Infusions.Describe(id).Name, locked ? $"этаж {depth}" : current ? "✓" : "",
                    current ? Tone.Teal : Tone.Paper, locked ? $"Победите хранителя на этаже {depth}." : null));
            }
            Panel Details(int index)
            {
                if (index == 0) return Specialization();
                var id = recipes[index - 1];
                var recipe = Infusions.Describe(id);
                var panel = new Panel { { recipe.Name, Tone.Gold }, recipe.Effect, "" };
                if (Run.Rules.NoFlask) panel.Add("В этом испытании можно менять настой, но нельзя пить из фляги.", Tone.Ember);
                panel.Add($"Сейчас: {Labels.Flask(Hero, Hero.Infusion)}");
                if (id != Hero.Infusion)
                    panel.Add($"Станет: {Labels.Flask(Hero, id)}", Tone.Teal);
                if (Hero.Wears(Relic.Ink)) panel.Add("Чернильный омут восстановит всю ману.", Tone.Violet);
                panel.Space();
                if (id == Hero.Infusion) panel.Hint("Уже во фляге.");
                else if (options[index].Blocked == null) panel.Hint("Enter — сменить настой бесплатно.");
                return panel;
            }
            selected = Menu.Choose(new Page("Дары хранителей", options, Details)
            {
                Header = Labels.Overview(Hero),
                Tag = Labels.Progress(Run)
            }, selected);
            if (selected < 0) return;
            if (selected == 0) talents.Specialize();
            else if (Hero.Infusion != recipes[selected - 1]) session.Play(new Decision.Infuse(recipes[selected - 1]));
        }
    }

    private static string AfterVictory(Dungeon room) => room.Depth switch
    {
        Dungeon.CampaignDepth => "Победа завершит кампанию.",
        Dungeon.FinalDepth => "Победа завершит Эхо.",
        _ when room.Route == Route.Boss => $"Победа откроет этаж {room.Depth + 1}.",
        _ => $"Победа в любом зале откроет этаж {room.Depth + 1}."
    };

    private void RouteHint(Panel panel, Dungeon room)
    {
        if (Run.Cache != null) panel.Add("Вход закроет тайник у колодца.", Tone.Gold);
        if (Run.Trade != null) panel.Add("Вход закроет обмен с путником.", Tone.Gold);
        if (Run.SecretUnlocked && Run.DisplayDepth < Dungeon.SecretDepth)
            panel.Add($"Найдена схема склепа · этаж {Dungeon.SecretDepth}.", Tone.Teal);
        if (room.Route == Route.Secret)
            panel.Add($"{room.Enemies[0].Name} · две фазы.", Tone.Ember);
        else if (Run.SecretUnlocked && Run.DisplayDepth == Dungeon.SecretDepth)
            panel.Add("По схеме открыт четвёртый зал.", Tone.Violet);
        ContractScreen.RouteHint(panel, Run, room.Route);
    }

    private Panel NextHall(Dungeon room, StoryPage[] story)
    {
        var panel = new Panel();
        string hall = Labels.Hall(room);
        panel.Add(room.Route == Route.Boss ? hall : $"←  {hall}  →", Tone.Gold);
        if (story.LastOrDefault() is { Options.Length: > 0 })
            panel.Add(NameScreen.BeforeFight, Tone.Teal);
        RouteHint(panel, room);
        panel.Add(AfterVictory(room), Tone.Teal);
        if (story.LastOrDefault() is { } entry && Run.Cleared == entry.Floor)
            panel.Add($"N Имена · Новая запись · {entry.Speaker}", Tone.Teal);
        if (!_plan && (CacheScreen.Status(Run) ?? TradeScreen.Status(Run)) is { } status) panel.Add(status, Tone.Gold);
        if (room.Route != Route.Secret)
            panel.Add("Враги: " + string.Join(" · ", room.Enemies.Select(e => e.Name)));
        if (room.Enemies.FirstOrDefault(e => e.Catalyst != Catalyst.None) is { } host)
            panel.Add($"◆ {host.Name} · {Bestiary.Aura(host.Catalyst).Name}. Enter — разведка.", Tone.Gold);
        if (room.Hazards.Count > 0)
            panel.Add("Угрозы: " + string.Join(" · ", room.Hazards.Select(h => Dungeon.Describe(h).Name)), Tone.Red);
        else if (room.Route != Route.Secret) panel.Add("Нет дополнительных угроз", Tone.Green);
        if (room.LeavesSeal)
            panel.Add($"Печать: −{Dungeon.SealPenalty} п. п. к обоим сопротивлениям.", Tone.Red);
        panel.AddRange(Labels.Prize(room));
        if (room.Route == Route.Secret) panel.Add(room.Enemies[0].Type.Warning!, Tone.Ember);
        if (PrayerScreen.Unlocked(Run)) PrayerScreen.Stock(panel, Hero);
        panel.Space();
        if (PathScreen.Available(Hero) is { } gift)
            panel.Add($"◆ Новый дар: {gift} [9]", Tone.Violet);
        if (Hero.Points > 0) panel.Add($"◇ Распределите очки талантов [3]: {Hero.Points}", Tone.Teal);
        if (Hero.SkillSlots > Hero.Skills.Count) panel.Add("◇ Есть свободное место для умения [2]", Tone.Teal);
        if (Run.Cleared == 0 && Hero.Inventory.Bag.Any(item => item.Rarity == ItemRate.Magical))
            panel.Hint("В сумке [4] лежит магический предмет.");
        return panel;
    }

    private Panel Profile()
    {
        var panel = CharacterSheet.Profile(Hero);
        panel.Space();
        panel.Hint($"{Labels.Seed(Run.Seed)} · Ходов {Run.Turns} · Убито {Run.Kills}");
        panel.Space();
        if (PrayerScreen.Unlocked(Run)) PrayerScreen.Stock(panel, Hero);
        if (Run.Returns > 0) panel.Add($"Возвратов по молитве · {Run.Returns}", Tone.Violet);
        panel.AddRange(CharacterSheet.Learned(Hero));
        return panel;
    }

    private void Scout()
    {
        var rooms = Run.Routes.Select(Run.Scout).ToArray();
        var options = rooms.Select(r => new Option(Labels.Hall(r), r.Route == Route.Secret ? "Босс" :
            r.Hunt != null ? "Охота" : $"Угроз: {r.Hazards.Count}", r.Route switch
            {
                Route.Shelter => Tone.Green,
                Route.Treasury => Tone.Gold,
                _ => Tone.Red
            })).ToArray();
        string action = rooms.Length == 1 ? "Обязательный бой" : "Выберите один зал";
        var header = Labels.Overview(Hero);
        header.Add(AfterVictory(rooms[0]), Tone.Teal);
        var shortcuts = new List<Key>();
        if (Run.OffersContracts || Run.Contract != null) shortcuts.Add(Key.C);
        if (Run.Story.LastOrDefault() is { Options.Length: > 0 })
        {
            header.Add(NameScreen.BeforeFight, Tone.Teal);
            shortcuts.Add(Key.N);
        }
        var (choice, key) = Menu.Select(() => new Page($"{Labels.Floor(Run.DisplayDepth)} · {action}", options, i => Threats(rooms[i]))
        {
            Header = header,
            Draw = layout => CampScene.Scout(layout, rooms),
            Horizontal = rooms.Length > 1,
            Shortcuts = shortcuts,
            Tag = Dungeon.Region(Run.DisplayDepth)
        }, _route);
        if (choice < 0) return;
        _route = choice;
        if (key == Key.C) ContractScreen.Open(session);
        else if (key == Key.N) NameScreen.Open(session);
        else Enter(rooms[choice].Route);
    }

    private void Enter(Route route)
    {
        if (route == Route.Secret)
        {
            var room = Run.Scout(route);
            var boss = room.Enemies[0];
            var risk = new Panel
            {
                { $"{boss.Name} · две фазы", Tone.Ember },
                "Кровотечение усилит «Взыскание».",
                "Защита сбережёт ману и наложит",
                "на Сборщика шок на 3 такта.",
                { "За склепом этаж 7, затем врата.", Tone.Teal }
            };
            if (!Menu.Confirm(Labels.Hall(room), risk, "Войти в склеп")) return;
        }
        if (Run.Contract?.BreaksOn(route) == true &&
            !Menu.Confirm("Повтор зала", "Вы уже были в этом зале. Если войдёте снова, потеряете награду за контракт.",
                "Войти и сорвать контракт")) return;
        PrayerScreen.Enter(session, new Decision.Enter(route));
    }

    private Panel Threats(Dungeon room)
    {
        var panel = new Panel();
        RouteHint(panel, room);
        if (room.LeavesSeal)
            panel.Add($"После победы оба сопротивления навсегда снизятся на {Dungeon.SealPenalty} п. п.", Tone.Red);
        if (PrayerScreen.Unlocked(Run)) PrayerScreen.Stock(panel, Hero);
        AppendThreats(panel, Hero, room);
        return panel;
    }

    internal static void AppendThreats(Panel panel, Character hero, Dungeon room)
    {
        if (room.Hunt is { } hunt)
            panel.Add($"Охота · {Bestiary.Get(hunt.Kind).Name}. За победу над отрядом: {hunt.Prize.Name}.", Tone.Gold);
        if (room.Hazards.Count == 0) panel.Add("Без дополнительных угроз", Tone.Green);
        foreach (var hazard in room.Hazards)
        {
            var rule = Dungeon.Describe(hazard);
            panel.Add($"◆ {rule.Name} · {rule.Effect}", Tone.Red);
        }
        var battle = Battle.Begin(hero, room);
        panel.Add($"Ваша инициатива {TacticalInfo.Speed(battle.HeroInitiative)}", Tone.Teal);
        foreach (var enemy in room.Enemies)
        {
            panel.Space();
            BattleLog.EnemyDetails(panel, enemy, battle);
            if (room.Visit == null)
            {
                if (Essence.From(room, enemy) is { } material)
                    panel.Add($"Эссенция «{material.Name}» · шанс {Essence.Chance}%", Tone.Copper);
                var pages = Grimoire.Pages(enemy.Kind).Where(id => !hero.Knows(id)).Select(id => Skill.Get(id).Name).ToArray();
                if (pages.Length > 0)
                    panel.Add($"Шанс на страницу {Grimoire.Chance(room, enemy)}% · {string.Join(" / ", pages)}", Tone.Violet);
                else panel.Hint("Все страницы этого врага изучены.");
            }
        }
        if (room.Hunt is { Prize: var prize })
        {
            panel.Space();
            panel.Title("Награда охоты · сверх обычной добычи");
            panel.AddRange(GearInfo.Describe(prize));
        }
        foreach (var enemy in room.Enemies)
        {
            if (MonsterLoot.For(room, enemy) is not { } pool) continue;
            panel.Space();
            panel.Title($"Добыча · {enemy.Name}");
            panel.Add($"Может выпасть одна вещь. Шанс по {Chance(pool.PerThousand)}, всего {Chance(pool.PerThousand * pool.Items.Length)}.", Tone.Gold);
            panel.Hint(room.Visit == null ? "Чтобы получить добычу, победите весь отряд."
                : "Бросок уже учтён. Вернитесь с добычей в убежище.");
            bool Matches(Item item) => hero.Path != Ascendancy.None && item.RequiredPath == hero.Path;
            foreach (var item in pool.Items.OrderByDescending(Matches))
            {
                panel.Add(item.Name, Matches(item) ? Tone.Green : GearInfo.Color(item));
                panel.Add(item.Effect);
            }
        }

        static string Chance(int perThousand) => perThousand % 10 == 0
            ? $"{perThousand / 10}%" : $"{perThousand / 10},{perThousand % 10}%";
    }
}

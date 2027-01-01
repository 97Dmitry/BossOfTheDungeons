namespace BossOfTheDungeons.Presentation.Campaigns;

internal enum EndAction { Close, Defeat, Review, Retry, EnterEcho, OpenAtlas, Names }

internal static class TitleScreen
{
    private static readonly RunRules[] Trials =
    [
        new(RunMode.Challenge, ChallengeId.NoFlask),
        new(RunMode.Challenge, ChallengeId.SelfReliant)
    ];

    public static RunRules Challenge(int index) => Trials[index];

    public static Page Challenges() =>
        new("Испытания", Trials.Select(rule => new Option(rule.Name, Color: Tone.Teal)).ToArray(),
            i => Conditions(Challenge(i)))
        {
            Tag = "ОДНО УСЛОВИЕ НА ВЕСЬ ПОХОД"
        };

    private static Panel Conditions(RunRules rules)
    {
        var panel = new Panel { { $"Цель · {rules.Goal}", Tone.Gold } };
        if (rules.NoFlask)
            panel.Add("Пить из фляги нельзя. Можно отдыхать, лечиться и снимать состояния другими способами.");
        else if (rules.SelfReliant)
            panel.Add("Реакции запрещены в обоих наборах. Остальные поддержки, ауры и свойства вещей работают.");
        else if (rules.OneLife)
        {
            panel.Add("В Атласе доступен только Пролом. Первое поражение в любом бою завершает поход.", Tone.Ember);
            panel.Hint("До вылазки можно выбрать путь и опасности. На развилке можно забрать добычу.");
        }
        if (!rules.OneLife) panel.Add("Поражение завершает поход.", Tone.Ember);
        panel.Hint("После победы или гибели можно разобрать бои и начать заново с тем же сидом и правилами.");
        return panel;
    }

    private static void Storage(Panel panel, string? chroniclePath)
    {
        if (chroniclePath == null) return;
        panel.Add("В Хронике останутся имя и класс героя, сид, режим, итог, открытия и рекорды.", Tone.Violet);
        panel.Add(Terminal.SafeText(chroniclePath), Tone.Dim);
    }

    public static Page Start(Campaign? run, int? seed, bool save, string? chroniclePath = null)
    {
        var choices = new List<Option>();
        if (run != null)
            choices.Add(new(run.DecisionsLeft == 0 ? "Просмотреть поход" :
                run.State is CampaignState.Fallen or CampaignState.Completed or CampaignState.Victory ? "Итоги похода" : "Продолжить",
                run.Rules.HasGoal ? run.Rules.Name : run.Atlas is { } atlas ? $"Атлас · {atlas.Rank}" : Labels.Floor(run.DisplayDepth), Tone.Teal));
        choices.AddRange([new("Новый поход", Color: Tone.Gold), new("Полевой справочник"),
            new("Испытания", Color: Tone.Teal), new("Одна жизнь", Color: Tone.Ember)]);
        if (save)
        {
            choices.Add(new("Хроника", Color: Tone.Violet));
            choices.Add(new("Создать игру", "2–4", Tone.Teal));
            choices.Add(new("Подключиться", Color: Tone.Teal));
        }
        choices.Add(new("Мастерская залов", Color: Tone.Teal));
        choices.Add(new("Выйти"));

        Panel Intro(int index)
        {
            var panel = new Panel();
            if (index == 0 && run != null)
            {
                panel.Title(Labels.Identity(run.Hero));
                string state = run.State switch
                {
                    CampaignState.Fighting => $"Бой · такт {run.Battle!.Round}",
                    CampaignState.Camp when run.Atlas != null => "Убежище",
                    CampaignState.Crossroads => "Развилка",
                    CampaignState.Camp => $"Лагерь перед этажом {run.Depth}",
                    CampaignState.Crowned => "Корона собора",
                    CampaignState.Fallen => "Герой пал",
                    CampaignState.Victory => "Цель достигнута",
                    _ => "Эхо пройдено"
                };
                string region = run.Atlas == null ? Dungeon.Region(run.DisplayDepth)
                    : run.Atlas.InTrial ? $"Испытание · побед {run.Atlas.TrialWins.Length}/4"
                    : run.Atlas.Active is { } district ? Atlas.Describe(district).Name : "Атлас Изнанки";
                panel.Add($"{region} · {state}");
                panel.Add(run.Rules.HasGoal ? $"{run.Rules.Name} · {run.Rules.Goal}" : Labels.Progress(run), Tone.Teal);
                if (run.Atlas is { Active: not null } trip)
                {
                    if (!trip.InTrial && trip.Active != District.Heart) panel.Add(Labels.AtlasRoute(trip.CurrentRoute));
                    panel.Title(AtlasScreen.AtRisk(trip));
                }
                panel.Hint($"{Labels.Seed(run.Seed)} · Убито {run.Kills} · Ходов {run.Turns}");
                Storage(panel, chroniclePath);
            }
            else
            {
                switch (index - (run == null ? 0 : 1))
                {
                    case 0:
                        panel.Add($"Четыре хранителя · {Dungeon.CampaignDepth} этажей. Отнимите корону у Звонаря, чтобы открыть Эхо.");
                        panel.Hint("В кампании и Эхе гибель без молитвы о возврате завершит поход.");
                        Storage(panel, chroniclePath);
                        if (seed is { } number) panel.Hint(Labels.Seed(number));
                        break;
                    case 1:
                        panel.Add("Как выбрать зал, пережить удар, связать умения с поддержками и подобрать снаряжение.");
                        panel.Hint("Нажмите ? во время похода, чтобы открыть справочник.");
                        break;
                    case 2:
                        panel.Add("Без фляги · победите Звонаря на 16-м этаже. Пить из фляги нельзя.");
                        panel.Add("Своими руками · пройдите 24-й этаж без реакций.");
                        panel.Hint("Выберите одно испытание. Поражение завершает поход.");
                        Storage(panel, chroniclePath);
                        break;
                    case 3:
                        panel.AddRange(Conditions(new RunRules(RunMode.OneLife)));
                        Storage(panel, chroniclePath);
                        break;
                    case 4 when save:
                        Storage(panel, chroniclePath);
                        panel.Hint("Здесь можно повторить поход с тем же сидом и правилами.");
                        break;
                    case 5 when save:
                        panel.Title("Поход отряда · от 2 до 4 героев");
                        panel.Add("Укажите файл SQLite для похода или запись .botd для пробы отряда. Играйте по локальной сети или через ретранслятор в интернете.");
                        panel.Hint("При передаче хоста друг получит историю решений, включая покупки и награды.");
                        break;
                    case 6 when save:
                        panel.Title("Войти по приглашению хоста");
                        panel.Add("Введите HTTPS-адрес из приглашения. Сверьте с другом отпечаток хоста и код заявки.");
                        panel.Hint("Одиночный поход остаётся у вас.");
                        break;
                    case 7 when save:
                    case 4 when !save:
                        panel.Title("Собственный маршрут");
                        panel.Add("Создайте залы, врагов и награды. Испытайте путь в одиночку или соберите отряд.");
                        panel.Hint("Каждому понадобится своя копия набора. Пробная добыча остаётся в мастерской.");
                        break;
                    default:
                        panel.Add(save ? "Если поход не удалось сохранить, перед выходом игра повторит запись."
                            : "Поход не сохраняется. После выхода вернуться в него нельзя.");
                        break;
                }
            }
            return panel;
        }

        return new Page("B O S S   O F   T H E   D U N G E O N S", choices, Intro)
        {
            Tag = save ? "АВТОСОХРАНЕНИЕ" : "БЕЗ СОХРАНЕНИЯ",
            Draw = Sanctuary.Title,
            Animated = true
        };
    }

    public static Page Classes(int seed, RunRules rules = default, string? chroniclePath = null)
    {
        var classes = Enum.GetValues<CharacterClassEnum>();
        var profiles = classes.Select(kind => Character.Create(Labels.Class(kind), kind).Stats()).ToArray();
        Panel Describe(int index)
        {
            var kind = classes[index];
            var stats = profiles[index];
            var panel = new Panel();
            Storage(panel, chroniclePath);
            if (rules.HasGoal)
                panel.Add(rules.OneLife ? "В Атласе только Пролом. Первое поражение завершит поход."
                    : rules.NoFlask ? "Пить из фляги нельзя." : "Реакции запрещены в обоих наборах.", Tone.Ember);
            var profile = Archetypes.For(kind);
            var rhythm = Rhythm.For(kind);
            panel.Title($"{profile.Name}  ·  {profile.Style}");
            panel.Add($"{Skill.Get(profile.First).Name}  +  {Skill.Get(profile.Second).Name}", Tone.Teal);
            panel.Add($"Жизнь {stats.Life}   Барьер {stats.Barrier}   Мана {stats.Mana}");
            panel.Add($"Инициатива {TacticalInfo.Speed(stats.Initiative)}", Tone.Teal);
            panel.Add($"{rhythm.Resource} {rhythm.Limit} → {rhythm.Name} на 2 хода", Tone.Gold);
            panel.Add(profile.Opening);
            panel.Add("После 4-го этажа · " + string.Join(" · ", Talents.Paths(kind).Select(p => Talents.Describe(p).Name)), Tone.Violet);
            panel.Add(rhythm.Builds, Tone.Copper);
            panel.Add(rhythm.Effect);
            panel.Add($"Сила {stats.Strength}   Ловкость {stats.Dexterity}   Интеллект {stats.Intelligence}");
            panel.Hint("Умения можно сменить в лагере. Выбранный класс определяет усиление и доступные подклассы.");
            return panel;
        }

        return new Page(rules.HasGoal ? rules.Name : "Кто спустится к собору?", classes.Select(c => new Option(Labels.Class(c))).ToArray(),
            Describe)
        {
            CompactTitle = rules.HasGoal ? rules.Name : "Выбор класса",
            Header = new Panel { { $"Цель · {rules.Goal}", Tone.Teal } },
            Tag = Labels.Seed(seed, compact: true),
            Draw = layout => Sanctuary.Classes(layout, profiles),
            Animated = true,
            Horizontal = true
        };
    }

    public static EndAction End(Menu menu, Campaign run, DefeatAnalysis? defeat, bool readOnly)
    {
        bool fallen = run.State == CampaignState.Fallen;
        bool crowned = run.State == CampaignState.Crowned;
        bool victory = run.State == CampaignState.Victory;
        var story = run.Story;
        var panel = new Panel();
        panel.Title(Labels.Identity(run.Hero));
        if (defeat != null) DefeatScreen.Summary(panel, defeat);
        else if (fallen) panel.Add("Герой пал до своего первого хода.", Tone.Red);
        panel.Space();
        panel.Add(run.State switch
        {
            CampaignState.Victory => "Цель достигнута. Поход завершён.",
            CampaignState.Fallen => "На воротах стало на одно имя меньше.",
            CampaignState.Crowned => "Звонарь умолк. На медном ободе колокола проступает ваше имя. Теперь вы — хозяин подземелья.",
            _ => "Отзвук угас. Впервые за сотню лет горожане открывают ворота и читают уцелевшие имена."
        });
        if (crowned && story.FirstOrDefault() is { Ending: { } ending } first)
        {
            panel.Add(ending, Tone.Teal);
            panel.Add(first.Dialogue, Tone.Gold);
        }
        if (run.Atlas?.LastReturn is { Kind: ReturnKind.Lost } trip)
            panel.Add($"Потеряно в вылазке: {trip.Cargo.Gold} з. · {trip.Cargo.Shards} оск. · вещей {trip.Cargo.Drops.Length}", Tone.Red);
        panel.Space();
        panel.Add($"{Labels.Progress(run)} · Убито: {run.Kills}");
        panel.Add($"Ходов: {run.Turns} · Тактов: {run.ElapsedTicks} · Ковок: {run.Crafts}", Tone.Teal);
        panel.Hint(Labels.Seed(run.Seed));
        panel.Space();
        if (fallen && run.LastTurn != null)
        {
            panel.Title("Последний ход");
            BattleLog.Append(panel, run.LastTurn);
        }
        if (story.Length != 0)
        {
            panel.Title($"N · {NameScreen.Title}");
            foreach (var entry in story)
                panel.Add($"{entry.Title} · {entry.Inscription}", Tone.Copper);
            if (!crowned && story[0].Ending is { } scene) panel.Add(scene);
            panel.Space();
        }
        if (crowned)
        {
            panel.Hint(run.Rules.HasGoal ? "Чтобы достичь цели, войдите в Эхо. Если погибнете, поход закончится."
                : "Кампания завершена. В Эхе ещё 8 этажей с дополнительной угрозой. Хранители вернутся парами. Если погибнете без молитвы о возврате, поход закончится.");
            panel.Add("Перед 17-м и 21-м этажами нажмите C в лагере, чтобы выбрать контракт и награду.", Tone.Violet);
        }
        var actions = new List<(EndAction Id, Option Option)>();
        if (fallen) actions.Add((EndAction.Defeat, new("Причина гибели", Color: Tone.Gold)));
        if (crowned && !readOnly) actions.Add((EndAction.EnterEcho,
            new("Войти в Эхо", $"Этажи {Dungeon.CampaignDepth + 1}–{Dungeon.FinalDepth}", Tone.Violet)));
        if (run.State == CampaignState.Completed && !readOnly)
        {
            actions.Add((EndAction.OpenAtlas, new("Открыть Атлас", "Изнанка", Tone.Gold)));
            panel.Insert(0, new Line(run.Rules.OneLife
                ? "В Атласе только Пролом. При поражении поход завершится."
                : "В Изнанке три района и Сердце города. Если проиграете без молитвы о возврате, вернётесь в убежище и потеряете добычу этой вылазки. Герой и победа в Эхе сохранятся.", Tone.Teal));
        }
        actions.Add((EndAction.Review, new("Разбор боёв", Color: Tone.Teal)));
        if ((fallen || victory) && !readOnly) actions.Add((EndAction.Retry, new("Повторить поход")));
        actions.Add((EndAction.Close, new(readOnly ? "Закрыть журнал" : "Главное меню")));
        string outcome = fallen ? "Герой пал" : victory ? "Победа" : crowned ? "Корона собора" : "Тишина под городом";
        if (run.Rules.HasGoal) outcome += $" · {run.Rules.Name}";
        var page = new Page(outcome, actions.Select(a => a.Option).ToArray(), _ => panel)
        {
            Header = run.Rules.HasGoal ? new Panel { { $"Цель · {run.Rules.Goal}", Tone.Teal } } : [],
            Tag = readOnly ? "ТОЛЬКО ЧТЕНИЕ" : run.Atlas == null ? Labels.Floor(run.DisplayDepth) : Labels.Progress(run),
            Shortcuts = story.Length == 0 ? [] : [Key.N],
            Footer = story.Length == 0 ? null : "↑↓ Enter  N имена  [ ] текст  Esc",
            Aside = _ => Illustrations.Chronicle(run)
        };
        var (selected, key) = menu.Select(() => page, 0);
        if (key == Key.N) return EndAction.Names;
        return selected < 0 ? EndAction.Close : actions[selected].Id;
    }
}

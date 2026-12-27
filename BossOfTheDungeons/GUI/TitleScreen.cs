namespace BossOfTheDungeons.GUI;

internal enum EndAction { Close, Defeat, Review, Retry, EnterEcho, OpenAtlas }

internal static class TitleScreen
{
    public static Page Start(Campaign? run, int? seed, bool save)
    {
        var choices = new List<Option>();
        if (run != null)
            choices.Add(new(run.DecisionsLeft == 0 ? "Просмотреть поход" :
                run.State is CampaignState.Fallen or CampaignState.Completed ? "Итоги похода" : "Продолжить",
                run.Atlas is { } atlas ? $"Атлас · {atlas.Rank}" : Labels.Floor(run.DisplayDepth), Tone.Teal));
        choices.AddRange([new("Новый поход", Color: Tone.Gold), new("Полевой справочник"), new("Выйти")]);

        Panel Intro(int index)
        {
            var panel = new Panel();
            if (index == 0 && run != null)
            {
                panel.Title(Labels.Identity(run.Hero));
                string state = run.State switch
                {
                    CampaignState.Fighting => $"Бой · ход {run.Battle!.Round}",
                    CampaignState.Camp when run.Atlas != null => "Убежище",
                    CampaignState.Crossroads => "Развилка",
                    CampaignState.Camp => $"Лагерь перед этажом {run.Depth}",
                    CampaignState.Crowned => "Корона собора",
                    CampaignState.Fallen => "Герой пал",
                    _ => "Эхо пройдено"
                };
                string region = run.Atlas == null ? Dungeon.Region(run.DisplayDepth)
                    : run.Atlas.Active is { } district ? Atlas.Describe(district).Name : "Атлас Изнанки";
                panel.Add($"{region} · {state}");
                panel.Add(Labels.Progress(run), Tone.Teal);
                if (run.Atlas is { Active: not null } trip) panel.Title(AtlasScreen.AtRisk(trip));
                panel.Hint($"Зерно {run.Seed} · Убито {run.Kills} · Ходов {run.Turns}");
            }
            else
            {
                switch (index - (run == null ? 0 : 1))
                {
                    case 0:
                        panel.Add("С каждым ударом колокола с городских ворот исчезает одно имя.");
                        panel.Add("Спуститесь в собор и отнимите корону у Звонаря.");
                        panel.Hint($"Четыре хранителя · {Dungeon.CampaignDepth} этажей · Одна жизнь{(seed == null ? "" : $" · Зерно {seed}")}");
                        break;
                    case 1:
                        panel.Add("Как пережить удар, связать умения, собрать доспех и не погибнуть у врат.");
                        panel.Hint("Справочник доступен по ? в любой момент похода.");
                        break;
                    default:
                        panel.Add(save ? "Вернуться в терминал. Прогресс хранится в журнале похода."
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

    public static Page Classes(int seed)
    {
        var classes = Enum.GetValues<CharacterClassEnum>();
        var profiles = classes.Select(kind => Character.Create(Labels.Class(kind), kind).Stats()).ToArray();
        Panel Describe(int index)
        {
            var kind = classes[index];
            var stats = profiles[index];
            var panel = new Panel();
            panel.Title(Labels.Class(kind) + "   ·   " + (kind switch
            {
                CharacterClassEnum.Warrior => "Сталь и раны",
                CharacterClassEnum.Shadow => "Яды и добивание",
                _ => "Пламя и гроза"
            }));
            panel.Add(kind switch
            {
                CharacterClassEnum.Warrior => "Больше всего здоровья. Сломайте броню группы Разломом, затем бейте Стальным ударом.",
                CharacterClassEnum.Shadow => "Наложите несколько доз яда Двойным ударом и соберите оставшийся урон Отсечением.",
                _ => "Начинает бой с барьером. Грозовая сеть усиливает урон Огненного шара по всей группе."
            });
            panel.Add($"Жизнь {stats.Life}   Барьер {stats.Barrier}   Мана {stats.Mana}", Tone.Teal);
            var rhythm = Rhythm.For(kind);
            panel.Add($"{rhythm.Resource} → {rhythm.Name}. {rhythm.Builds}", Tone.Gold);
            panel.Add(rhythm.Effect);
            panel.Add($"Сила {stats.Strength}   Ловкость {stats.Dexterity}   Интеллект {stats.Intelligence}");
            panel.Add("Специализации: " + string.Join(" · ", Talents.Paths(kind).Select(p => Talents.Describe(p).Name)), Tone.Violet);
            panel.Hint("Все умения доступны каждому классу. Можно менять их между боями.");
            return panel;
        }

        return new Page("Кто спустится к собору?", classes.Select(c => new Option(Labels.Class(c))).ToArray(),
            Describe)
        {
            Tag = $"ЗЕРНО  {seed}",
            Draw = layout => Sanctuary.Classes(layout, profiles),
            Horizontal = true
        };
    }

    public static EndAction End(Menu menu, Campaign run, DefeatAnalysis? defeat, bool readOnly)
    {
        bool fallen = run.State == CampaignState.Fallen;
        bool crowned = run.State == CampaignState.Crowned;
        var panel = new Panel();
        panel.Title(Labels.Identity(run.Hero));
        if (defeat != null) DefeatScreen.Summary(panel, defeat);
        panel.Space();
        panel.Add(fallen
            ? "На воротах стало на одно имя меньше."
            : crowned
                ? "Звонарь умолк. На медном ободе колокола проступает ваше имя. Теперь вы — хозяин подземелья."
                : "Отзвук угас. Впервые за сотню лет горожане открывают ворота и читают все имена.");
        panel.Space();
        panel.Add($"{Labels.Progress(run)} · Убито: {run.Kills}");
        panel.Add($"Ходов: {run.Turns} · Ковок: {run.Crafts} · Зерно {run.Seed}", Tone.Teal);
        panel.Space();
        if (fallen && run.LastTurn != null)
        {
            panel.Title("Последний ход");
            BattleLog.Append(panel, run.LastTurn);
        }
        if (crowned)
        {
            panel.Hint("Кампания завершена. Можно остановиться здесь или войти в Эхо: ещё 8 этажей с дополнительной угрозой. Хранители вернутся парами. В случае гибели поход закончится.");
            panel.Add("[C] В лагере перед этажами 17 и 21 можно взять контракт на выбранную вещь.", Tone.Violet);
        }
        var actions = new List<(EndAction Id, Option Option)>();
        if (fallen) actions.Add((EndAction.Defeat, new("Причина гибели", Color: Tone.Gold)));
        if (crowned && !readOnly) actions.Add((EndAction.EnterEcho,
            new("Войти в Эхо", $"Этажи {Dungeon.CampaignDepth + 1}–{Dungeon.FinalDepth}", Tone.Violet)));
        if (run.State == CampaignState.Completed && !readOnly)
        {
            actions.Add((EndAction.OpenAtlas, new("Открыть Атлас", "Изнанка", Tone.Gold)));
            panel.Insert(0, new Line("Изнанка · Три района и Сердце города. При поражении вы вернётесь в убежище без поклажи. Герой и победа в Эхе сохранятся.", Tone.Teal));
        }
        actions.Add((EndAction.Review, new("Разбор боёв", Color: Tone.Teal)));
        if (fallen && !readOnly) actions.Add((EndAction.Retry, new("То же зерно заново")));
        actions.Add((EndAction.Close, new(readOnly ? "Закрыть журнал" : "Главное меню")));
        int selected = menu.Choose(new Page(fallen ? "Герой пал" : crowned ? "Корона собора" : "Тишина под городом",
            actions.Select(a => a.Option).ToArray(), _ => panel)
        {
            Tag = readOnly ? "ТОЛЬКО ЧТЕНИЕ" : Labels.Floor(run.DisplayDepth),
            Aside = _ => Illustrations.Chronicle(run)
        });
        return selected < 0 ? EndAction.Close : actions[selected].Id;
    }
}

using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

// Navigation only changes the selected view. Accepting a decision invalidates every
// earlier preview, including bag indices and the unchecked branches of a route.
internal sealed partial class Journey
{
    private readonly CampaignSession _session;
    private readonly int _seed;
    private readonly Stack<Sheet> _parents = new();
    private string? _message;
    private CharacterClassEnum _replacement;
    private bool _readOnly;
    private int _nextSeed;
    private EquipmentSnapshot? _equipmentSnapshot;
    public int FitPage { get; private set; }

    public void Compare(int delta)
    {
        if (Current.Fitting is not { } fitting || Exiting) return;
        int count = fitting.Pages.Count;
        FitPage = (FitPage + Math.Sign(delta) + count) % count;
    }

    public Campaign? Run => _session.Current;
    public string? HeroName { get; set; }
    public RunRules Rules { get; private set; }
    public Screen Screen { get; private set; }
    public string Title { get; private set; } = "";
    public string? Notice => _session.SaveError is { } error ? $"Не удалось сохранить поход. {error}" : _message;
    public bool Exiting { get; private set; }
    public IReadOnlyList<Choice> Choices { get; private set; } = [];
    public int Selected { get; private set; }
    private Choice Current => Choices[Selected];
    public string AdjustHint => Current.Adjust == null ? "" : Current.Hint;
    public bool CanGoBack => _parents.Count > 0 || Screen is Screen.Loot or Screen.Log or Screen.Inspect or Screen.Replace ||
        Screen == Screen.Classes && Run != null;

    public string AcceptLabel => Screen switch
    {
        Screen.Classes => "Начать поход",
        Screen.Log or Screen.Inspect => "Вернуться",
        Screen.Confirmation or Screen.Replace => Current.Name,
        _ when Current.Story != null && Current.Order != null => Current.Name,
        _ when Current.Open != null => "Открыть",
        _ when IsTurnList && Choices.Count > 1 =>
            Selected == 0 ? "Первый ход" : Selected == Choices.Count - 1 ? "К началу" : "Следующий ход",
        Screen.Archive when Current.OnAccept != null && _parents.Count > 0 => "Повторить условия",
        _ when Current.OnAccept != null => Current.Name,
        _ when Screen == Screen.Archive || Screen == Screen.Review => CanGoBack ? "Вернуться" : ExitLabel,
        _ when Screen == Screen.Loot => "Продолжить",
        _ when Current.Order is Decision.Encounter => "Войти в бой",
        _ when Current.Order is Decision.Equip => "Надеть",
        _ when Current.Order is Decision.Learn or Decision.Train or Decision.LearnAtlas => "Изучить",
        _ when Current.Order is Decision.Buy or Decision.BuyPrayer or Decision.BuySkill => "Купить",
        _ when Current.Order != null => "Подтвердить",
        _ when _parents.Count > 0 => "Вернуться",
        _ => Current.Name
    };

    public Journey(CampaignSession session, int seed)
    {
        _session = session;
        _nextSeed = _seed = seed;
        if (session.LoadError is { } error)
            Show(Screen.Error, "Поход недоступен", [new("В меню", error)]);
        else if (Run == null) NewRun();
        else Resume();
    }

    private void Show(Screen screen, string title, IReadOnlyList<Choice> choices, int index = 0)
    {
        FitPage = 0;
        if (screen is Screen.Gear or Screen.Shop or Screen.Forge)
            _equipmentSnapshot ??= new EquipmentSnapshot(Run!);
        else if (screen != Screen.Confirmation) _equipmentSnapshot = null;
        Screen = screen;
        Title = title;
        Choices = choices.Count > 0 ? choices : [new("Назад", "Здесь пока нет доступных действий.")];
        Selected = Math.Clamp(index, 0, Choices.Count - 1);
        _message = null;
        if (screen != Screen.Battle) Orders = null;
    }

    private void Navigate(Sheet page)
    {
        _parents.Push(new(Screen, Title, Choices, Selected, FitPage));
        Show(page.Screen, page.Title, page.Rows, page.Selected);
    }

    public void NewRun(RunRules rules = default)
    {
        if (_session.LoadError != null || _readOnly || Exiting) return;
        _nextSeed = _seed;
        Classes(rules);
    }

    private void Classes(RunRules rules, int selected = 0)
    {
        _parents.Clear();
        Rules = rules;
        Target = 0;
        _mode = ActionKind.Attack;
        _beforeLog = default;
        Show(Screen.Classes, "Кто спустится к собору?", Enum.GetValues<CharacterClassEnum>().Select(id =>
        {
            var profile = Archetypes.For(id);
            return new Choice(profile.Name, $"{profile.Opening} {rules.Name} · Сид {_nextSeed}");
        }).ToArray(), selected);
    }

    private void ChooseClass(CharacterClassEnum heroClass)
    {
        if (Run == null || _session.Archive == null)
        {
            Start(heroClass, replace: Run != null);
            return;
        }
        _replacement = heroClass;
        string warning = $"Вы начинаете новый поход. Класс — {Archetypes.For(heroClass).Name}. Поход героя «{Run.Hero.Name}» будет заменён. " +
            "Вернуться к нему будет нельзя.";
        Show(Screen.Replace, "Заменить поход?", [new("Отмена", warning), new("Заменить поход", warning)]);
    }

    private void Start(CharacterClassEnum heroClass, bool replace)
    {
        string name = string.IsNullOrWhiteSpace(HeroName)
            ? heroClass == CharacterClassEnum.Mage ? "Искра" : Archetypes.For(heroClass).Name
            : HeroName.Trim();
        if (!Character.ValidName(name)) _message = "Проверьте имя героя. Длина от 1 до 18 знаков.";
        else if (_session.Start(name, heroClass, _nextSeed, Rules, replace)) Resume();
    }

    private void Resume(bool reward = false)
    {
        _parents.Clear();
        var run = Run!;
        Rules = run.Rules;
        if (run.State == CampaignState.Fallen)
            End(Screen.Defeat, "Герой пал");
        else if (run.DecisionsLeft == 0)
        {
            var view = Overview(run);
            Show(view.Screen, view.Title, view.Rows);
            _message = "Журнал заполнен. Поход можно только просмотреть.";
        }
        else if (run.Battle != null) BattleMenu();
        else if (reward && run.LastReturned && run.History[^1] is not Decision.Extract)
            Show(Screen.Loot, "Молитва о возврате", [new("Продолжить", "Герой выжил. Молитва израсходована. Выберите бой заново.")]);
        else if (reward && run.Atlas?.LastReturn is { } trip)
            Show(Screen.Loot, AtlasMenu.Outcome(trip), AtlasMenu.ReturnRows(trip));
        else if (reward && run.LastRewards is { } loot)
            Show(Screen.Loot, run.Atlas == null ? "Добыча" : "Добыча вылазки", CampMenu.RewardsFor(run, loot));
        else if (run.State == CampaignState.Crowned)
            End(Screen.Crowned, "Корона собора", new("Войти в Эхо", "Ещё восемь этажей, контракты и два хранителя у каждых врат.", Order: new Decision.EnterEcho()));
        else if (run.State == CampaignState.Completed)
            End(Screen.Completed, "Эхо пройдено", new("Открыть Атлас", "Исследуйте районы Изнанки, соберите три печати и откройте Сердце города.", Order: new Decision.OpenAtlas()));
        else if (run.State == CampaignState.Victory)
            End(Screen.Victory, "Цель достигнута");
        else if (run.State == CampaignState.Crossroads)
            Show(Screen.Crossroads, "Развилка", AtlasMenu.Crossroads(run));
        else
        {
            Arrive(run);
            var camp = CampMenu.Choices(run, _session.Archive?.Book.Knowledge).ToList();
            camp.Add(ReviewChoice(run) with { Site = _session.Archive == null ? CampSite.Archive : null });
            if (_session.Archive != null) camp.Add(ArchiveChoice() with { Site = CampSite.Archive });
            AtWell = camp.SingleOrDefault(choice => choice.Site == CampSite.Well);
            AtGate = camp.SingleOrDefault(choice => choice.Story != null)?.Story;
            Show(Screen.Camp, run.Atlas == null ? "Лагерь" : "Убежище", camp);
        }
    }

    private void Repeat(int seed, RunRules rules, string name, CharacterClassEnum heroClass)
    {
        _nextSeed = seed;
        HeroName = name;
        Classes(rules, (int)heroClass);
    }

    private void End(Screen screen, string title, Choice? advance = null)
    {
        var run = Run!;
        string detail = $"{run.Rules.Name} · Побед {run.Cleared} · Врагов убито {run.Kills} · Тактов {run.ElapsedTicks}.";
        if (run.Atlas != null) detail += $" Корон {run.Atlas.Crowns}.";
        Choice exit = new("В меню", detail);
        Choice restart = new("Повторить поход", $"{detail} Снова с первого этажа в том же режиме. Сид {run.Seed}.")
        {
            OnAccept = () => Repeat(run.Seed, run.Rules, run.Hero.Name, run.Hero.Class)
        };
        var rows = new List<Choice>();
        if (advance != null) rows.Add(advance);
        if (_session.Archive == null) rows.Add(restart);
        rows.Add(exit);
        if (_session.Archive != null) rows.Add(restart);
        rows.Add(ReviewChoice(run));
        if (run.Story is { Length: > 0 } stories)
        {
            rows.Add(StoryBook.Link(stories));
            // Show the ending on the first row so Enter still advances or restarts the run.
            rows[0] = rows[0] with { Story = stories[0] };
        }
        if (_session.Archive != null) rows.Add(ArchiveChoice());
        Show(screen, title, rows);
    }

    public void Select(int index)
    {
        if (Exiting || (uint)index >= Choices.Count || index == Selected) return;
        Selected = index;
        FitPage = 0;
        _message = null;
    }

    public void Move(int delta) => Select((Selected + delta % Choices.Count + Choices.Count) % Choices.Count);

    public void Adjust(int delta)
    {
        if (Exiting || delta == 0) return;
        if (Screen == Screen.Talents) { ChangeBranch(delta); return; }
        if (Screen == Screen.Battle) Aim(Orders!.Shift(delta));
        else if (Current.Adjust is { } change)
        {
            var choices = Choices.ToArray();
            if (Current.SharedSlot)
            {
                for (int i = 0; i < choices.Length; i++)
                    if (choices[i] is { SharedSlot: true, Adjust: { } adjust }) choices[i] = adjust(delta);
            }
            else choices[Selected] = change(delta);
            Choices = choices;
            if (Current.Fitting is { } fitting) FitPage = Math.Min(FitPage, fitting.Pages.Count - 1);
            _message = null;
        }
        else if (Screen != Screen.Gear) Move(delta);
    }

    public void Back()
    {
        if (Exiting) return;
        if (Filter != null) { EndTalentSearch(cancel: true); return; }
        if (TalentChart != null) { CloseTalentChart(cancel: true); return; }
        if (Screen is Screen.PartyPractice or Screen.PartyResult) PartyPractice = null;
        if (Practice != null)
        {
            if (Screen is Screen.Inspect or Screen.Log) CloseLog();
            else LeavePractice();
            return;
        }
        if (_parents.TryPop(out var parent))
        {
            if (parent.Screen == Screen.Battle) BattleMenu(parent.Selected);
            else Show(parent.Screen, parent.Title, parent.Rows, parent.Selected);
            FitPage = parent.FitPage;
            return;
        }
        switch (Screen)
        {
            case Screen.Classes when Run != null:
            case Screen.Loot or Screen.Replace: Resume(); break;
            case Screen.Log or Screen.Inspect: CloseLog(); break;
            default: Exiting = true; break;
        }
    }

    public void Confirm()
    {
        if (Exiting) return;
        if (Filter != null) { EndTalentSearch(cancel: false); return; }
        if (TalentChart != null)
        {
            if (TalentChart.Link >= 0) TakeLink(TalentChart.Link);
            else CloseTalentChart(cancel: false);
            return;
        }
        var choice = Current;
        if (choice.Blocked != null) return;
        if (PartyPractice != null)
        {
            if (Screen == Screen.PartyPractice) SubmitPartyAction();
            else Back();
            return;
        }
        if (Practice != null)
        {
            if (Screen == Screen.Battle) PlayPracticeTurn(Orders!.Action(Selected));
            else Back();
            return;
        }
        if (_equipmentSnapshot != null && (choice.Order != null || choice.Open != null) && !_equipmentSnapshot.IsCurrent(Run!))
        {
            Resume();
            _message = "Вещи в сумке или лавке изменились. Выберите вещь заново.";
            return;
        }
        if (choice.Open != null)
        {
            Navigate(choice.Open());
            return;
        }
        if (IsTurnList && Choices.Count > 1) { Move(1); return; }
        if (_readOnly) { Back(); return; }
        if (choice.Confirmation is { } question)
        {
            Navigate(new Sheet(Screen.Confirmation, "Подтвердить?", [
                new("Отмена", question) { Story = choice.Story },
                new("Подтвердить", question, Order: choice.Order) { OnAccept = choice.OnAccept, Story = choice.Story }]));
            return;
        }
        if (choice.Order is { } order) Play(order);
        else if (choice.OnAccept != null) choice.OnAccept();
        else if (Screen == Screen.Classes) ChooseClass((CharacterClassEnum)Selected);
        else if (Screen == Screen.Replace && Selected == 1) Start(_replacement, replace: true);
        else Back();
    }

    private void Play(Decision order)
    {
        var result = _session.Play(order);
        if (result.Status != DecisionStatus.Accepted)
        {
            _message = result.Status switch
            {
                DecisionStatus.Unavailable => "Сейчас это действие недоступно.",
                DecisionStatus.ExitReserved => "Последняя запись нужна для возвращения с добычей.",
                DecisionStatus.InsufficientSpace => $"В журнале мало места. Для боя нужно записей — {result.RequiredEntries}.",
                _ => "В журнале похода нет места."
            };
            return;
        }
        _parents.Clear();
        if (order is Decision.Encounter) Target = 0;
        _mode = ActionKind.Attack;
        if (Run!.Battle != null && Run.DecisionsLeft > 0 && order is Decision.Act act && act.Command.TargetsEnemy())
            BattleMenu(Selected);
        else if (order is Decision.Testimony)
        {
            Resume();
            if (Screen == Screen.Camp) Navigate(StoryBook.Pages(Run!.Story));
        }
        else if (order is Decision.Temper or Decision.Refine)
        {
            int index = order is Decision.Temper temper ? temper.Index : ((Decision.Refine)order).Index;
            var resultItem = Run.Hero.Inventory.Bag[index];
            Show(Screen.Loot, "Результат ковки", [new(resultItem.Name, EquipmentMenu.ItemInfo(resultItem))]);
        }
        else Resume(order is Decision.Act or Decision.Encounter or Decision.Extract);
    }
}

using BossOfTheDungeons.Application.Sessions;

namespace BossOfTheDungeons.Presentation.Campaigns;

internal sealed class Game(Menu menu, ICampaignStore? store, int? seed)
{
    public bool? NetworkHost { get; private set; }
    public bool Workshop { get; private set; }

    public int Run()
    {
        using var campaign = CampaignSession.Open(store);
        if (campaign.LoadError is { } error)
        {
            menu.Show("Не удалось открыть поход", new Panel
            {
                { Terminal.SafeText(error), Tone.Red },
                "Если файл доступен, выйдите из игры и сделайте резервную копию перед новым походом.",
                { Terminal.SafeText(store!.Location), Tone.Dim }
            });
        }
        UpdateNotice(campaign);
        while (!menu.Exiting)
        {
            int choice = menu.Choose(TitleScreen.Start(campaign.Current, seed, store != null, store?.Location));
            if (choice < 0) break;
            if (campaign.Current == null) choice++;
            switch (choice)
            {
                case 0: Explore(campaign); break;
                case 1:
                    if (NewRun(campaign, seed)) Explore(campaign);
                    break;
                case 2: Guide.Show(menu); break;
                case 3:
                    int index = menu.Choose(TitleScreen.Challenges());
                    if (index >= 0 && NewRun(campaign, seed, TitleScreen.Challenge(index))) Explore(campaign);
                    break;
                case 4:
                    if (NewRun(campaign, seed, new RunRules(RunMode.OneLife))) Explore(campaign);
                    break;
                case 5 when campaign.Archive is { } archive:
                    var repeat = ArchiveScreen.Open(menu, archive, () => UpdateNotice(campaign));
                    if (repeat is { } start && NewRun(campaign, start.Seed, start.Rules, start.Class)) Explore(campaign);
                    break;
                case 6 or 7 when store != null:
                    NetworkHost = choice == 6;
                    return Finish(campaign);
                case 8 when store != null:
                case 5 when store == null:
                    Workshop = true;
                    return Finish(campaign);
                default: return Finish(campaign);
            }
        }
        return Finish(campaign);
    }

    private int Finish(CampaignSession campaign)
    {
        bool saved = campaign.Flush();
        UpdateNotice(campaign);
        return saved ? 0 : 1;
    }

    private void UpdateNotice(CampaignSession campaign)
    {
        menu.Knowledge = campaign.Archive?.Book.Knowledge ?? Discoveries.Empty;
        menu.Warning = campaign.SaveError is { } error ? "Не сохранено: " + Terminal.SafeText(error)
            : campaign.Current?.DecisionsLeft switch
            {
                0 => "Журнал заполнен · только просмотр",
                <= 128 and int left => $"Журнал · Осталось решений: {left}",
                _ => campaign.Archive?.Error == null ? null : "Ошибка хроники · откройте «Хронику»"
            };
    }

    private bool NewRun(CampaignSession campaign, int? forcedSeed, RunRules rules = default, CharacterClassEnum? initial = null)
    {
        bool replace = campaign.RequiresReplacement;
        if (replace)
        {
            var warning = campaign.LoadError != null
                ? "Не удалось прочитать журнал. Сохранение нового похода перезапишет его. Отменить замену нельзя."
                : $"Поход героя «{campaign.Current!.Hero.Name}» будет заменён. Вернуться к нему уже нельзя.";
            if (!menu.Confirm("Новый поход", warning, "Заменить поход")) return false;
        }
        int number = forcedSeed ?? Random.Shared.Next();
        int index = menu.Choose(TitleScreen.Classes(number, rules, store?.Location), (int)(initial ?? default));
        if (index < 0) return false;
        var heroClass = (CharacterClassEnum)index;
        string? name = menu.Name(Labels.Class(heroClass));
        if (name == null || !campaign.Start(name, heroClass, number, rules, replace)) return false;
        UpdateNotice(campaign);
        return true;
    }

    private void Explore(CampaignSession campaign)
    {
        var session = new Session(campaign, menu, () => UpdateNotice(campaign));
        while (!menu.Exiting)
        {
            var run = session.Run;
            if (run.DecisionsLeft == 0)
            {
                Chronicle.ReadOnly(run, menu);
                return;
            }
            switch (run.State)
            {
                case CampaignState.Camp:
                    if (!new CampScreen(session).Open()) return;
                    break;
                case CampaignState.Fighting:
                    if (!new BattleScreen(session).Open()) return;
                    break;
                case CampaignState.Crossroads:
                    if (!new AtlasScreen(session).Continue()) return;
                    break;
                default:
                    var action = Chronicle.End(run, menu);
                    if (action == EndAction.EnterEcho) session.Play(new Decision.EnterEcho());
                    else if (action == EndAction.OpenAtlas) session.Play(new Decision.OpenAtlas());
                    else if (action == EndAction.Retry) NewRun(campaign, run.Seed, run.Rules, run.Hero.Class);
                    else return;
                    break;
            }
        }
    }
}

internal sealed class Session(CampaignSession campaign, Menu menu, Action refresh, Func<bool>? finished = null)
{
    public Session(Campaign run, Menu menu, Action checkpoint) : this(CampaignSession.InMemory(run), menu, checkpoint) { }

    public Campaign Run => campaign.Current ?? throw new InvalidOperationException("Поход ещё не начат.");
    public Menu Menu => menu;
    public bool Finished => finished?.Invoke() == true;
    public Character Hero => Run.Hero;

    // OpeningEvents also survive save/load. Only a new encounter confirmed in
    // this session starts an animation, once, on entering the battle screen.
    private bool _opening;
    public bool TakeOpening()
    {
        bool play = _opening;
        _opening = false;
        return play;
    }

    public void Encyclopedia() => menu.OpenEncyclopedia(Run);

    public bool Play(Decision decision)
    {
        if (Finished) return false;
        var result = campaign.Play(decision);
        if (result.Status == DecisionStatus.Accepted)
        {
            _opening = decision is Decision.Encounter && Run.Battle is { } battle &&
                (battle.OpeningEvents.Count != 0 || battle.Enemies.Any(e => e.Boss));
            refresh();
            return true;
        }
        if (result.Status == DecisionStatus.Unavailable)
        {
            menu.Show("Действие недоступно", new Panel { "Ход не потрачен. Выберите другое действие." });
            return false;
        }
        var message = result.Status switch
        {
            DecisionStatus.JournalFull => "Доступен только просмотр похода.",
            DecisionStatus.ExitReserved => "Последняя запись нужна, чтобы выйти с добычей.",
            _ => $"Для боя не хватает места в журнале. Нужно свободных записей — {result.RequiredEntries}."
        };
        var panel = new Panel { message };
        if (Run.State == CampaignState.Crossroads) panel.Add("Заберите добычу в убежище.", Tone.Gold);
        menu.Show("Предел журнала", panel);
        return false;
    }
}

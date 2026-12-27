using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons;

internal sealed class Game(Menu menu, SaveStore? store, int? seed)
{
    private Campaign? _current;
    private string? _loadError;
    private bool _unsaved;

    public int Run()
    {
        using var session = store?.OpenSession();
        try
        {
            _current = store?.Read();
            menu.Warning = JournalNotice();
        }
        catch (Exception error) when (IsSaveError(error))
        {
            _loadError = Terminal.SafeText(error.Message);
            menu.Show("Не удалось открыть поход", new Panel
            {
                { _loadError, Tone.Red },
                "Журнал сохранён без изменений. Скопируйте его перед началом новой игры.",
                { Terminal.SafeText(store!.FilePath), Tone.Dim }
            });
        }
        while (!menu.Exiting)
        {
            bool exists = _current != null;
            int choice = menu.Choose(TitleScreen.Start(_current, seed, store != null));
            if (choice < 0) break;
            if (!exists) choice++;
            switch (choice)
            {
                case 0: Explore(); break;
                case 1:
                    if (NewRun(seed)) Explore();
                    break;
                case 2: Guide.Show(menu); break;
                case 3: return Finish();
            }
        }
        return Finish();
    }

    private int Finish()
    {
        if (_unsaved) Checkpoint();
        return _unsaved ? 1 : 0;
    }

    private static bool IsSaveError(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException;

    private string? JournalNotice() => _current?.DecisionsLeft switch
    {
        0 => "Журнал заполнен · только просмотр",
        <= 128 and int left => $"Журнал · Осталось решений: {left}",
        _ => null
    };

    private void Checkpoint()
    {
        try
        {
            store?.Write(_current!);
            menu.Warning = JournalNotice();
            _unsaved = false;
        }
        catch (Exception error) when (IsSaveError(error))
        {
            _unsaved = true;
            menu.Warning = "Не сохранено: " + Terminal.SafeText(error.Message);
        }
    }

    private bool NewRun(int? forcedSeed)
    {
        if (_loadError != null || _current != null)
        {
            var warning = _loadError != null
                ? "Старый журнал не удалось прочитать. Новый поход перезапишет его."
                : $"Поход героя «{_current!.Hero.Name}» будет заменён. Вернуться к нему уже нельзя.";
            if (!menu.Confirm("Новый поход", warning, "Заменить поход")) return false;
        }
        int number = forcedSeed ?? Random.Shared.Next();
        int index = menu.Choose(TitleScreen.Classes(number));
        if (index < 0) return false;
        var heroClass = (CharacterClassEnum)index;
        string? name = menu.Name(Labels.Class(heroClass));
        if (name == null) return false;
        _current = Campaign.Start(name, heroClass, number);
        _loadError = null;
        Checkpoint();
        return true;
    }

    private void Explore()
    {
        var session = new Session(_current!, menu, Checkpoint);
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
                    else if (action == EndAction.Retry)
                    {
                        if (NewRun(run.Seed)) session = new Session(_current!, menu, Checkpoint);
                    }
                    else return;
                    break;
            }
        }
    }
}

internal sealed class Session(Campaign run, Menu menu, Action checkpoint)
{
    // One entry and, at most, one flask and one paid action per round.
    // Keep this admission check out of replay: older clients had no reserve.
    private const int FightBudget = 1 + 2 * Battle.RoundLimit;
    public Campaign Run => run;
    public Menu Menu => menu;
    public Character Hero => run.Hero;

    public bool Play(Decision decision)
    {
        int needed = decision switch
        {
            Decision.Enter => FightBudget,
            Decision.Venture => FightBudget + 1,
            Decision.SwitchSkills when run.State == CampaignState.Crossroads => 2,
            _ => 1
        };
        if (run.DecisionsLeft < needed)
        {
            var message = run.DecisionsLeft == 0 ? "Доступен только просмотр похода."
                : decision is Decision.SwitchSkills ? "Последняя запись оставлена на выход с поклажей."
                : $"Для боя в журнале нужно свободных записей: {needed}.";
            var panel = new Panel { message };
            if (run.State == CampaignState.Crossroads) panel.Add("Заберите поклажу в убежище.", Tone.Gold);
            menu.Show("Предел журнала", panel);
            return false;
        }
        if (!run.Play(decision))
        {
            menu.Show("Действие недоступно", new Panel { "Условия не выполнены. Ход не потрачен." });
            return false;
        }
        checkpoint();
        return true;
    }
}

using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal enum Screen { Classes, Camp, Gear, Talents, Battle, Log, Loot, Victory, Defeat, Replace, Error }

internal sealed record Choice(string Name, string Detail, string? Blocked = null,
    Decision? Order = null, Screen? Next = null, Forecast? Forecast = null, string Hint = "");

// Input changes the current selection. Confirm is the only path to a new journal entry.
internal sealed partial class Journey
{
    private readonly CampaignSession _session;
    private readonly int _seed;
    private string? _message;
    private CharacterClassEnum _replacement;
    private Slot[] _slots = [];

    public Campaign? Run => _session.Current;
    public Screen Screen { get; private set; }
    public string Title { get; private set; } = "";
    public string? Notice => _session.SaveError is { } error ? $"Не удалось сохранить поход. {error}" : _message;
    public bool Exiting { get; private set; }
    public IReadOnlyList<Choice> Choices { get; private set; } = [];
    public int Selected { get; private set; }

    public Journey(CampaignSession session, int seed)
    {
        _session = session;
        _seed = seed;
        if (session.LoadError is { } error)
            Show(Screen.Error, "Поход недоступен", [new("Выйти", error)]);
        else if (Run is { Cleared: > Dungeon.BossInterval } or
        { Cleared: Dungeon.BossInterval, State: not CampaignState.Camp })
            Show(Screen.Error, "Продолжите в терминале",
                [new("Выйти", "Оконная версия охватывает первые четыре этажа. Сохранение не изменено.")]);
        else if (Run == null) Classes();
        else Resume();
    }

    private void Show(Screen screen, string title, IReadOnlyList<Choice> choices, int index = 0)
    {
        Screen = screen;
        Title = title;
        Choices = choices;
        Selected = index;
        _message = null;
        if (screen != Screen.Battle) Combat = null;
    }

    private void Classes()
    {
        Target = 0;
        _mode = ActionKind.Attack;
        _beforeLog = default;
        _slots = [];
        Show(Screen.Classes, "Выбор героя", Enum.GetValues<CharacterClassEnum>().Select(id =>
        {
            var profile = Archetypes.For(id);
            return new Choice(profile.Name, profile.Opening);
        }).ToArray());
    }

    private void ChooseClass(CharacterClassEnum heroClass)
    {
        if (Run == null || _session.Archive == null)
        {
            Start(heroClass, replace: Run != null);
            return;
        }
        _replacement = heroClass;
        string warning = $"Новый герой ({Archetypes.For(heroClass).Name}) заменит поход героя «{Run.Hero.Name}». " +
            "Вернуться к старому журналу будет нельзя.";
        Show(Screen.Replace, "Заменить поход?", [new("Отмена", warning), new("Заменить поход", warning)]);
    }

    private void Start(CharacterClassEnum heroClass, bool replace)
    {
        string name = heroClass == CharacterClassEnum.Mage ? "Искра" : Archetypes.For(heroClass).Name;
        if (_session.Start(name, heroClass, _seed, replace: replace)) Resume();
    }

    private void Resume(bool reward = false)
    {
        if (Run!.State == CampaignState.Fallen)
            Show(Screen.Defeat, "Герой пал", EndChoices($"Этаж {Run.DisplayDepth} · Побед {Run.Cleared} · Врагов убито {Run.Kills}"));
        else if (Run.Battle != null) BattleMenu();
        else if (reward && Run.LastRewards is { } loot)
            Show(Screen.Loot, "Добыча", CampMenu.RewardsFor(Run.Hero, loot));
        else if (Run.Cleared == Dungeon.BossInterval)
            Show(Screen.Victory, "Хранитель повержен", EndChoices(_session.Archive == null
                ? "Ржавые врата пройдены. Поход без сохранения завершён."
                : "Ржавые врата пройдены. Продолжите с пятого этажа в терминале с тем же файлом сохранения."));
        else Show(Screen.Camp, "Лагерь", CampMenu.Choices(Run));
    }

    private Choice[] EndChoices(string detail)
    {
        Choice exit = new("Выйти", detail);
        Choice restart = new("Новый поход", detail, Next: Screen.Classes);
        if (_session.Archive == null) return [restart, exit];
        return Run!.State == CampaignState.Fallen ? [exit, restart] : [exit];
    }

    public void Select(int index)
    {
        if (Exiting || (uint)index >= Choices.Count || index == Selected) return;
        Selected = index;
        _message = null;
    }

    public void Move(int delta) => Select((Selected + delta % Choices.Count + Choices.Count) % Choices.Count);

    public void Adjust(int delta)
    {
        if (Screen == Screen.Battle)
        {
            var enemies = Run!.Battle!.Enemies;
            int[] alive = [.. Enumerable.Range(0, enemies.Count).Where(i => enemies[i].Alive)];
            Aim(alive[(Array.IndexOf(alive, Target) + delta % alive.Length + alive.Length) % alive.Length]);
        }
        else if (Screen == Screen.Gear)
        {
            var slots = Inventory.Slots(Run!.Hero.Inventory.Bag[Selected]);
            if (slots.Length == 1 || delta == 0) return;
            _slots[Selected] = slots.Single(slot => slot != _slots[Selected]);
            Gear(Selected);
        }
        else Move(delta);
    }

    private void Gear(int index) =>
        Show(Screen.Gear, "Снаряжение", CampMenu.Gear(Run!.Hero, _slots), index);

    public void Back()
    {
        if (Exiting) return;
        switch (Screen)
        {
            case Screen.Classes when Run != null:
            case Screen.Gear or Screen.Talents or Screen.Loot or Screen.Replace: Resume(); break;
            case Screen.Log: CloseLog(); break;
            default: Exiting = true; break;
        }
    }

    public void Confirm()
    {
        if (Exiting) return;
        var choice = Choices[Selected];
        if (choice.Blocked != null) return;
        if (choice.Order is { } order)
        {
            var result = _session.Play(order);
            if (result.Status != DecisionStatus.Accepted)
            {
                _message = result.Status == DecisionStatus.Unavailable
                    ? "Сейчас это действие недоступно." : "Недостаточно места в журнале похода.";
                return;
            }
            if (order is Decision.Enter) Target = 0;
            _mode = ActionKind.Attack;
            if (Run!.Battle != null && order is Decision.Act act && act.Command.TargetsEnemy())
                BattleMenu(Selected);
            else Resume(order is Decision.Act or Decision.Enter);
            return;
        }
        switch (choice.Next)
        {
            case Screen.Gear:
                var inventory = Run!.Hero.Inventory;
                _slots = inventory.Bag.Select(inventory.PreferredSlot).ToArray();
                Gear(0);
                return;
            case Screen.Talents:
                Show(Screen.Talents, "Таланты", CampMenu.TalentsFor(Run!.Hero));
                return;
            case Screen.Classes:
                Classes();
                return;
        }
        if (Screen == Screen.Classes) ChooseClass((CharacterClassEnum)Selected);
        else if (Screen == Screen.Replace && Selected == 1) Start(_replacement, replace: true);
        else Back();
    }
}

using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Network;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Infrastructure.Persistence;
using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Desktop;

internal sealed record Destination(string Name, string Detail, Action Open, string? Blocked = null);

internal sealed class Landing(string title, Destination[] rows, Action back,
    string? prompt = null, Action<string>? submit = null, string initial = "", Landing? previous = null)
{
    public string Title => title;
    public string? Prompt => prompt;
    public string Initial => initial;
    public IReadOnlyList<Choice> Rows { get; } = [.. rows.Select(r => new Choice(r.Name, r.Detail, r.Blocked))];
    // "Continue" may have appeared since the last visit. Remember the destination, not its index.
    public int Selected { get; private set; } = previous == null ? 0 :
        Math.Max(0, Array.FindIndex(rows, row => row.Name == previous.Rows[previous.Selected].Name));
    public void Back() => back();
    public void Submit(string text) => submit?.Invoke(text.Trim());
    public void Select(int index)
    {
        if ((uint)index < rows.Length) Selected = index;
    }
    public void Move(int delta) => Select((Selected + delta % rows.Length + rows.Length) % rows.Length);
    public void Confirm()
    {
        if (Rows[Selected].Blocked == null) rows[Selected].Open();
    }
}

// One window owns the current mode. Only a live campaign or Watch attempt holds a save lease.
internal sealed partial class GameClient : IDisposable
{
    private readonly Launch _launch;
    private readonly string? _slot;
    private CampaignSession? _active;
    private CampaignSession? _practice;
    private Landing? _home, _modes, _watchMenu;
    public bool Exiting { get; private set; }
    public Landing Page
    {
        get;
        private set { field = value; Notice = null; }
    } = null!;
    public Journey? Solo { get; private set; }
    public HallBrowser? Browser { get; private set; }
    public NetworkSession? Network { get; private set; }
    public string? Notice { get; private set; }
    public bool Still { get; private set; }

    public GameClient(Launch launch)
    {
        _launch = launch;
        Still = launch.Still;
        if (launch.Mod is { } path && launch.Host == null && launch.Guest == null)
        {
            if (File.Exists(launch.Record) || Directory.Exists(launch.Record))
                throw new IOException("Для записи попытки укажите новое имя файла.");
            Browse(path, launch.Edit);
            return;
        }
        _slot = launch.Save ? launch.Host == null && launch.Watch == null
            ? launch.Path ?? SaveStore.DefaultPath : SaveStore.DefaultPath : null;
        Home();
        Try(() =>
        {
            if (launch.Demo) Demo();
            else if (launch.Review != null) Review(launch.Review);
            else if (launch.Host != null || launch.Guest != null)
                Network = new(launch.Seed, launch.Host, launch.Guest, launch.Path, launch.Players, launch.Recovery,
                    launch.Mod == null ? null : ModFile.Read(launch.Mod));
            else if (launch.Watch != null) ConnectWatch(launch.Watch, launch.KeyFile, launch.Day, launch.Path);
            else if (launch.Capture != null && launch.Path != null) Continue();
        });
    }

    private void Try(Action action)
    {
        Notice = null;
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            Notice = ex is InvalidDataException ? ex.Message : "Не удалось открыть данные. Проверьте путь, права и доступность файла.";
        }
    }

    private void Home()
    {
        if (_active is { } session && !session.Flush())
        {
            Page = new("Ошибка сохранения", [
                new("Повторить запись", "Не закрывайте окно, пока не удалось записать журнал.", Home),
                new("Вернуться в поход", "Продолжить с последнего хода в памяти.", () => Solo = new(session, session.Current!.Seed))],
                () => Solo = new(session, session.Current!.Seed));
            Solo = null;
            return;
        }
        Solo = null;
        if (_active != _practice) _active?.Dispose();
        _active = null;
        Network?.Dispose();
        Network = null;
        CloseWatch();
        Notice = null;
        List<Destination> options = [];
        bool saved = _practice?.Current != null || File.Exists(_slot);
        if (saved) options.Add(new("Продолжить", "Вернуться к последнему решению одиночного похода.", () => Try(Continue)));
        options.Add(new("Новый поход", "Выберите режим, назовите героя и пройдите четыре региона Собора.", Modes));
        options.Add(new("Сетевой поход", "Соберите отряд из 2–4 игроков. К комнате могут присоединиться и игроки из терминала.",
            () => Network = new(_launch.Seed), _slot == null ? "Для отряда запустите игру с сохранением." : null));
        options.Add(new("Дозор", "Ежедневный поход, общая цель и таблица лучших результатов.", WatchMenu));
        options.Add(new("Хроника", "Попытки, рекорды и открытия в текущем файле.",
            () => Try(() => StartSolo().Archive()), _slot == null ? "Хроника доступна с сохранением." : null));
        options.Add(new("Разбор боя", "Просмотр решений одиночного героя или отряда без изменения файла.", ChooseReview));
        options.Add(new("Учебный бой", "Искра на втором этаже. Цели и прогноз видны до подтверждения. Сохранение не изменится.", Demo));
        options.Add(new("Мастерская залов", "Создайте свои залы, проверьте маршрут или соберите отряд с тем же набором.", Workshop));
        options.Add(new("Выйти", "Закрыть игру.", Quit));
        Page = _home = new("Собор безымянных", [.. options], Quit, previous: _home);
    }

    private void Modes()
    {
        RunRules[] rules = [default, new(RunMode.OneLife), new(RunMode.Challenge, ChallengeId.NoFlask),
            new(RunMode.Challenge, ChallengeId.SelfReliant)];
        Page = _modes = new("Новый поход", [.. rules.Select(r => new Destination(r.Name, r.Goal + ". " + (r switch
        {
            { OneLife: true } => "После гибели попытка завершается.",
            { NoFlask: true } => "Лечитесь умениями и отдыхайте в лагере.",
            { SelfReliant: true } => "В этом походе нельзя использовать реакции.",
            _ => "Пройдите Собор, затем откройте Эхо и Атлас Изнанки."
        }), () => NameHero(r)))], Home, previous: _modes);
    }

    private void NameHero(RunRules rules)
    {
        Page = new(rules.Name, [new("Имя героя", "До 18 знаков. Оставьте поле пустым для имени по умолчанию.", () => { })],
            Modes, "Имя героя", name =>
            {
                if (name.Length > 0 && !Character.ValidName(name))
                {
                    Notice = "Имя до 18 знаков. Разрешены буквы, цифры, пробел, дефис, апостроф и подчёркивание.";
                    return;
                }
                Try(() =>
                {
                    var game = StartSolo();
                    game.HeroName = name;
                    game.NewRun(rules);
                });
            });
    }

    private Journey StartSolo()
    {
        _active = _slot == null ? _practice ??= CampaignSession.Open() : CampaignSession.Open(new SaveStore(_slot));
        return Solo = new(_active, _launch.Seed ?? Random.Shared.Next());
    }

    private void Continue() => StartSolo();

    private void Demo()
    {
        _active = CampaignSession.Open();
        Solo = (_launch with { Demo = true, Save = false }).Begin(_active);
    }

    private void ChooseReview()
    {
        Page = new("Разбор боя", [new("Файл похода", "Укажите путь к файлу SQLite одиночного героя или отряда.", () => { })],
            Home, "Путь к файлу", path => Try(() => Review(path)), _slot ?? "");
    }

    private void Review(string path)
    {
        var saved = new SaveStore(path).ReadForReview() ?? throw new InvalidDataException("Сохранённый поход не найден.");
        if (saved.Party is { } party) Solo = Journey.PartyReview(party);
        else
        {
            var run = saved.Solo!;
            _active = CampaignSession.InMemory(run);
            Solo = new(_active, run.Seed);
            Solo.Review(true);
        }
    }

    public void Poll()
    {
        if (Browser != null)
        {
            Browser.Poll();
            if (Browser.Exiting)
            {
                if (_launch.Mod != null || Browser.CloseRequested) Quit();
                else { Browser = null; Workshop(); }
            }
            return;
        }
        Network?.Poll();
        if (Network?.Exiting == true || Solo?.Exiting == true)
        {
            Home();
            return;
        }
        PollWatch();
    }

    public void ToggleMotion() => Still = !Still;
    public bool Flush()
    {
        if (_launch.Record is { } path && Browser?.Recording is { } journal)
            WorkshopRecording.Write(path, journal);
        return _active?.Flush() ?? true;
    }
    private void Quit() => Exiting = true;

    public void Dispose()
    {
        Network?.Dispose();
        CloseWatch();
        if (_active != _practice) _active?.Dispose();
        _practice?.Dispose();
    }
}

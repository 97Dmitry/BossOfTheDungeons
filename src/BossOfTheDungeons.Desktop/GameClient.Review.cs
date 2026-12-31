using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Infrastructure.Persistence;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class GameClient
{
    private Landing? _reviewMenu;
    private string? _reviewPath;
    private string _recordingPath = "";

    private void ChooseReview()
    {
        Page = _reviewMenu = new("Разбор боя", [
            new("Открыть поход", "Разберите все встречи героя или отряда в сохранении SQLite.", () => AskSave(export: false)),
            new("Открыть запись", "Посмотрите один бой из файла .botd. Сохранение похода не понадобится.", AskRecording),
            new("Записать бой", "Выберите встречу в сохранении SQLite и запишите её в новый файл .botd.", () => AskSave(export: true))
        ], Home, previous: _reviewMenu);
    }

    private void AskRecording()
    {
        Page = new("Открыть запись", [new("Запись боя", "Укажите файл .botd с записью боя героя или отряда.", () => { })],
            ChooseReview, "Путь к файлу .botd", path => OpenOrShowError(() =>
            {
                Solo = Journey.WatchBattle(BattleRecordingFile.Read(path));
                _recordingPath = path;
            }), _recordingPath);
    }

    private void AskSave(bool export)
    {
        Page = new(export ? "Записать бой" : "Открыть поход",
            [new("Файл похода", "Укажите сохранение героя или отряда. Само сохранение останется без изменений.", () => { })],
            ChooseReview, "Путь к файлу SQLite", path =>
            {
                if (path.Length == 0) { Notice = "Укажите путь к сохранению."; return; }
                _reviewPath = path;
                if (export) AskNumber(path);
                else OpenOrShowError(() => Review(path));
            }, _reviewPath ?? _savePath ?? "");
    }

    private void AskNumber(string save, int? number = null)
    {
        const string hint = "Считайте встречи с первой, включая поражения. Оставьте поле пустым, чтобы записать последний бой.";
        Page = new("Записать бой", [new("Встреча", hint, () => { })], () => AskSave(export: true), "Номер встречи", text =>
        {
            if (text.Length == 0) AskDestination(save, null);
            else if (int.TryParse(text, out int chosen) && chosen > 0) AskDestination(save, chosen);
            else Notice = "Введите целое число от 1 или оставьте поле пустым.";
        }, number?.ToString() ?? "");
    }

    private void AskDestination(string save, int? number)
    {
        string title = number == null ? "Последний бой" : $"Встреча №{number}";
        const string hint = "Укажите новое имя файла .botd. В запись войдут сид и решения с начала похода, включая ответы у ворот.";
        Page = new("Записать бой", [new(title, hint, () => { })], () => AskNumber(save, number),
            "Новый файл .botd", path => OpenOrShowError(() =>
            {
                try
                {
                    var recording = BattleRecordingFile.Export(save, path, number);
                    _recordingPath = path;
                    Solo = Journey.WatchBattle(recording, exported: true);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Notice = "Не удалось записать бой. Проверьте путь к походу, права на запись и выберите новое имя файла.";
                }
            }));
    }

    private void Review(string path)
    {
        var saved = new SaveStore(path).ReadForReview() ?? throw new InvalidDataException("Сохранённый поход не найден.");
        if (saved.Party is { } party) Solo = Journey.PartyReview(party);
        else
        {
            var run = saved.Solo!;
            _session = CampaignSession.InMemory(run);
            Solo = new(_session, run.Seed);
            Solo.Review(true);
        }
    }
}

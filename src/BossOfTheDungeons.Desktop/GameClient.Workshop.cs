using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class GameClient
{
    private string _modPath = "my-halls.json";

    private void Browse(string path, bool edit)
    {
        int seed = _launch.Seed ?? 37;
        var session = edit ? ModFile.Edit(path, seed) : ModFile.Open(path, seed);
        Browser = new(session, _launch.Record != null, edit);
    }

    private void Workshop()
    {
        const string play = "Откройте готовый набор. Добыча останется в мастерской.";
        const string edit = "Укажите новый файл .json для создания примера или откройте существующий набор.";
        const string team = "Каждому понадобится своя копия набора. Прогресс хранится только до закрытия комнаты.";
        Destination Open(string label, string hint, Action<string> action) =>
            new(label, hint, () => Page = new(label, [new("Набор залов", hint, () => { })], Workshop,
                "Путь к файлу JSON", path => Try(() =>
                {
                    if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("Укажите файл набора.");
                    action(path);
                    _modPath = path;
                }), _modPath));
        Page = new("Мастерская залов", [
            Open("Создать или изменить", edit, path => Browse(path, true)),
            Open("Испытать маршрут", play, path => Browse(path, false)),
            Open("Собрать отряд", team, path => Network = new(_launch.Seed, pack: ModFile.Read(path), create: true)),
            Open("Войти по приглашению", team, path => Network = new(pack: ModFile.Read(path), create: false)),
            new("В главное меню", "Вернуться к заставке.", Home)
        ], Home);
    }
}

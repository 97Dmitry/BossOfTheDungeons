using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop;

internal sealed record Launch(bool Save, string? Path, int? Seed, bool Still, string? Capture, bool Demo,
    string? Review = null, string? Host = null, string? Guest = null, int? Players = null,
    string? Recovery = null, string? Watch = null, string? KeyFile = null, DateOnly? Day = null, bool Mute = false,
    string? Mod = null, string? Record = null, bool Edit = false, string? WatchBattle = null,
    string? Practice = null, int? Turn = null)
{
    public const string Help = """
        Собор безымянных · MonoGame
        --seed N        сид нового похода
        --save ФАЙЛ     открыть сохранение SQLite или начать новый поход
        --no-save       одиночный поход в памяти
        --review ФАЙЛ   разбор похода без изменения сохранения
        --watch-battle ФАЙЛ   открыть запись одного боя из .botd
        --host IP:ПОРТ|internet --save ФАЙЛ [--players 2..4]   создать или продолжить отряд
        --host IP:ПОРТ|internet --practice ФАЙЛ.botd [--turn N]   переиграть бой отряда с хода N
        --adr АДРЕС [--recover ФАЙЛ]   присоединиться или завершить передачу хоста
        --expedition АДРЕС --key-file ФАЙЛ [--save ФАЙЛ]   начать или продолжить Дозор
        --standings АДРЕС [ГГГГ-ММ-ДД]   рейтинг Дозора
        --demo          учебный бой мага на втором этаже без сохранения
        --mod ФАЙЛ      проверить залы и начать пробный поход без сохранения (по умолчанию сид 37)
        --edit ФАЙЛ     открыть редактор или создать новый файл .json из примера
        --host IP:ПОРТ|internet --mod ФАЙЛ [--players 2..4]   собрать отряд в мастерской
        --adr АДРЕС --mod ФАЙЛ   присоединиться со своей копией набора
        --record ФАЙЛ   с --mod записать завершённую попытку в новый файл при выходе
        --still         отключить движение и вспышки
        --mute          запустить без звука, настройки открываются клавишей F9
        --capture PNG   сохранить кадр меню, похода или разбора в новый файл .png и выйти
        """;

    public static Launch? Parse(string[] args)
    {
        bool save = true, still = false, demo = false, mute = false;
        int? seed = null, players = null, turn = null;
        string? practice = null;
        string? review = null, host = null, guest = null, recovery = null, watch = null, key = null;
        bool standings = false, edit = false;
        DateOnly? day = null;
        string? path = null, capture = null, mod = null, record = null, battle = null;
        for (int i = 0; i < args.Length; i++)
        {
            bool value = i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]) &&
                !args[i + 1].StartsWith("--", StringComparison.Ordinal);
            switch (args[i])
            {
                case "--seed" when value && !demo && seed == null && int.TryParse(args[i + 1], out int n):
                    seed = n; i++; break;
                case "--save" when value && save && path == null: path = args[++i]; break;
                case "--mod" when value && mod == null: mod = args[++i]; break;
                case "--edit" when value && mod == null: mod = args[++i]; edit = true; break;
                case "--record" when value && record == null: record = args[++i]; break;
                case "--review" when value && review == null: review = args[++i]; break;
                case "--watch-battle" when value && battle == null: battle = args[++i]; break;
                case "--host" when value && host == null: host = args[++i]; break;
                case "--practice" when value && practice == null: practice = args[++i]; break;
                case "--turn" when value && turn == null && int.TryParse(args[i + 1], out int action) && action > 0:
                    turn = action; i++; break;
                case "--adr" when value && guest == null: guest = args[++i]; break;
                case "--recover" when value && recovery == null: recovery = args[++i]; break;
                case "--players" when value && players == null && int.TryParse(args[i + 1], out int count) && count is >= 2 and <= 4:
                    players = count; i++; break;
                case "--key-file" when value && key == null: key = args[++i]; break;
                case "--expedition" when value && watch == null: watch = args[++i]; break;
                case "--standings" when value && watch == null:
                    watch = args[++i];
                    standings = true;
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        if (!DateOnly.TryParseExact(args[++i], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out var date)) return null;
                        day = date;
                    }
                    break;
                case "--no-save" when path == null: save = false; break;
                case "--demo" when path == null && seed == null: save = false; demo = true; break;
                case "--still": still = true; break;
                case "--mute": mute = true; break;
                case "--capture" when value && capture == null && args[i + 1].EndsWith(".png", StringComparison.OrdinalIgnoreCase):
                    capture = args[++i]; break;
                default: return null;
            }
        }
        int modes = new[] { review, host, guest, watch, battle }.Count(s => s != null);
        if (record != null && (mod == null || capture != null || modes > 0) ||
            mod != null && (review != null || battle != null || watch != null || recovery != null || path != null || demo || edit && modes > 0) ||
            modes > 1 || modes > 0 && !save || players != null && host == null ||
            capture != null && (host != null || guest != null || watch != null) ||
            host != null && path == null && mod == null && practice == null || recovery != null && guest == null ||
            turn != null && practice == null || practice != null &&
                (host == null || path != null || players != null || seed != null || mod != null) ||
            (guest != null || review != null || battle != null || standings) && path != null ||
            modes > 0 && host == null && seed != null ||
            (key != null) != (watch != null && !standings)) return null;
        return new Launch(save && mod == null && battle == null && practice == null, path, seed, still, capture, demo, review, host, guest, players,
            recovery, watch, key, day, mute, mod, record, edit, battle, practice, turn);
    }

    public Journey Begin(CampaignSession session)
    {
        if (!Demo) return new Journey(session, Seed ?? Random.Shared.Next());

        // Replay the handbook's decisions, never synthesize combat stats or drops.
        if (session.Archive != null || !session.Start("Искра", CharacterClassEnum.Mage, 37))
            throw new InvalidOperationException("Учебный бой можно начать только в новом походе без сохранения.");
        Decision[] steps = [
            new Decision.Learn(Talent.Vigor), new Decision.Equip(0, Slot.Gloves),
            new Decision.Enter(Route.Treasury), new Decision.Act(Command.Attack(SkillId.FireBall)),
            new Decision.Act(Command.Attack(SkillId.FireBall)), new Decision.Enter(Route.Shelter)
        ];
        foreach (var step in steps)
            if (session.Play(step).Status != DecisionStatus.Accepted)
                throw new InvalidOperationException("Не удалось воспроизвести учебный поход.");
        var game = new Journey(session, 37);
        game.Select(1);
        return game;
    }
}

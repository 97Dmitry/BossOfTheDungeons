using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop;

internal sealed record Launch(bool Save, string? Path, int? Seed, bool Still, string? Capture, bool Demo)
{
    public const string Help = """
        Собор безымянных · Ржавые врата · MonoGame
        --seed N        сид нового похода
        --save ФАЙЛ     открыть одиночный поход SQLite или начать новый
        --no-save       играть без чтения и записи похода
        --demo          учебный бой мага на втором этаже без сохранения
        --still         отключить движение и вспышки
        --capture PNG   записать первый кадр в новый файл .png и выйти
        """;

    public static Launch? Parse(string[] args)
    {
        bool save = true, still = false, demo = false;
        int? seed = null;
        string? path = null, capture = null;
        for (int i = 0; i < args.Length; i++)
        {
            bool value = i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1]) &&
                !args[i + 1].StartsWith("--", StringComparison.Ordinal);
            switch (args[i])
            {
                case "--seed" when value && !demo && seed == null && int.TryParse(args[i + 1], out int n):
                    seed = n; i++; break;
                case "--save" when value && save && path == null: path = args[++i]; break;
                case "--no-save" when path == null: save = false; break;
                case "--demo" when path == null && seed == null: save = false; demo = true; break;
                case "--still": still = true; break;
                case "--capture" when value && capture == null && args[i + 1].EndsWith(".png", StringComparison.OrdinalIgnoreCase):
                    capture = args[++i]; break;
                default: return null;
            }
        }
        return new Launch(save, path, seed, still, capture, demo);
    }

    public Journey Begin(CampaignSession session)
    {
        if (!Demo) return new Journey(session, Seed ?? Random.Shared.Next());

        // Replay the handbook's decisions, never synthesize combat stats or drops.
        if (session.Archive != null || !session.Start("Искра", CharacterClassEnum.Mage, 37))
            throw new InvalidOperationException("Для учебного боя нужна новая сессия без сохранения.");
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

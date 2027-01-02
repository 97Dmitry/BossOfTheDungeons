using System.Collections.Immutable;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Application.Workshop;

public readonly record struct WorkshopStep(string HallId, Command? Command, string? ExitId);

public sealed record WorkshopJournal(string PackId, int Schema, string Checksum, int Seed,
    ImmutableArray<WorkshopStep> Steps)
{
    // At most one flask per action, then a single passage. The graph is acyclic.
    private const int StepsPerHall = 2 * Initiative.MaxActions + 1;

    public WorkshopRun Restore(HallPack pack) => Restore(pack, Steps.IsDefault ? 0 : Steps.Length);

    public WorkshopRun Restore(HallPack pack, int count)
    {
        Validate(pack);
        if ((uint)count > Steps.Length) throw new ArgumentOutOfRangeException(nameof(count));
        var copy = new WorkshopRun(pack, Seed);
        for (int i = 0; i < count; i++)
        {
            var step = Steps[i];
            bool accepted = step.Command is { } command ? copy.Play(command) : copy.Take(step.ExitId!);
            if (!accepted) throw InvalidStep(i);
        }
        return copy;
    }

    // Check compatibility and the entire route before entering the first hall.
    // Only the simulation can check state-dependent rules like mana and victory.
    private void Validate(HallPack pack)
    {
        if (PackId != pack.Id)
        {
            string hint = PackId is { Length: >= 1 and <= 32 } && PackId.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
                ? $" Откройте набор «{PackId}»." : "";
            throw new InvalidDataException($"У журнала другой идентификатор набора.{hint}");
        }
        if (Schema != pack.Schema) throw new InvalidDataException($"Для повтора нужна версия схемы {Schema}.");
        if (Checksum != pack.Checksum)
        {
            string hint = Checksum is { Length: 64 } && Checksum.All(char.IsAsciiHexDigit)
                ? $" Нужна версия {Checksum}." : "";
            throw new InvalidDataException($"Контрольная сумма набора не совпадает с журналом.{hint}");
        }
        if (Steps.IsDefault || Steps.Length > pack.Halls.Length * StepsPerHall)
            throw new InvalidDataException("Неверное число решений в журнале мастерской.");

        Hall? hall = pack.Start;
        var progress = new WorkshopProgress(pack.Budget);
        for (int i = 0; i < Steps.Length; i++)
        {
            var step = Steps[i];
            if (hall == null || step.HallId != hall.Id) throw InvalidStep(i);
            if (step.Command is { } command)
            {
                if (step.ExitId != null || !Enum.IsDefined(command.Kind) || !Enum.IsDefined(command.Skill)
                    || (uint)command.Target >= hall.Enemies.Length) throw InvalidStep(i);
                continue;
            }
            var exit = hall.Exits.FirstOrDefault(e => e.Id == step.ExitId) ?? throw InvalidStep(i);
            progress = progress.After(exit.Talent) ?? throw InvalidStep(i);
            hall = exit.Target == null ? null : pack.Find(exit.Target);
        }
    }

    private static InvalidDataException InvalidStep(int index) =>
        new($"Недопустимое решение №{index + 1} в журнале мастерской.");
}

using System.Collections.Immutable;
using BossOfTheDungeons.Domain.Watch;

namespace BossOfTheDungeons.Application.Watch;

public sealed record WatchAttempt(DateOnly Day, Guid AttemptId, ImmutableArray<Decision> Decisions);

// The server supplies the day. Both sides independently derive its playable rules.
public sealed class WatchAssignment
{
    public string Player { get; }
    public DailyWatch Watch { get; }

    public WatchAssignment(string player, DateOnly day, int seed, string heroClass,
        IReadOnlyList<string>? order, int limit, int bossLife)
    {
        if (!Character.ValidName(player) || player.Trim() != player)
            throw new InvalidDataException("Сервер вернул недопустимое имя игрока.");
        Player = player;
        Watch = new DailyWatch(day);
        if (seed != Watch.Seed || heroClass != Watch.HeroClass.ToString() ||
            limit != DailyWatch.Limit || bossLife != DailyWatch.BossLife ||
            order == null || !order.SequenceEqual(Watch.Order.Select(route => route.ToString())))
            throw new InvalidDataException("Условия Дозора на сервере и в игре различаются. Сверьте версию игры с оператором.");
    }

    public void ValidateSlot(Campaign? existing) => ValidateSlot(Watch, Player, existing);

    public static void ValidateSlot(DailyWatch watch, string player, Campaign? existing)
    {
        if (existing != null && (!watch.Matches(existing) || existing.Hero.Name != player ||
            DailyWatch.Finished(existing) && watch.Evaluate(existing.AttemptId, existing.History) == null))
            throw new InvalidDataException("Этот поход не подходит для сегодняшнего Дозора. Укажите отдельный файл через --save.");
    }

    public WatchAttempt PrepareSubmission(Campaign run, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (run.Hero.Name != Player || !Watch.Matches(run) || !DailyWatch.Finished(run))
            throw new InvalidDataException("Отправить можно только свою завершённую попытку в сегодняшнем Дозоре.");

        // A regular campaign can continue past the guardian. Verify the exact
        // sequence to be submitted, including the final decision boundary.
        ImmutableArray<Decision> decisions = [.. run.History];
        if (Watch.Evaluate(run.AttemptId, decisions, token) == null)
            throw new InvalidDataException("Журнал попытки не соответствует правилам Дозора.");
        return new WatchAttempt(Watch.Day, run.AttemptId, decisions);
    }
}

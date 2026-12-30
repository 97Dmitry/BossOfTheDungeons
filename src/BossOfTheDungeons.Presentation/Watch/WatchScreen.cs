using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Domain.Watch;

namespace BossOfTheDungeons.Presentation.Watch;

public static class WatchScreen
{
    public static Campaign? Play(ICampaignStore store, DailyWatch watch, string alias, bool plain)
    {
        using var terminal = new Terminal(plain, ascii: false, still: false);
        return Play(new Menu(terminal), store, watch, alias);
    }

    internal static Campaign? Play(Menu menu, ICampaignStore store, DailyWatch watch, string alias)
    {
        using var campaign = CampaignSession.Open(store);
        if (campaign.LoadError != null) throw new InvalidDataException(campaign.LoadError);
        if (campaign.Current is { } existing &&
            (!watch.Matches(existing) || existing.Hero.Name != alias ||
                DailyWatch.Finished(existing) && watch.Evaluate(existing.AttemptId, existing.History) == null))
            throw new InvalidDataException("Этот поход не подходит для сегодняшнего Дозора. Укажите отдельный файл через --save.");

        var briefing = new Panel
        {
            { $"До полуночи UTC · {Labels.Class(watch.HeroClass)} · сид {watch.Seed}", Tone.Teal },
            $"Победите хранителя 4-го этажа. Лимит — {DailyWatch.Limit} решений. За каждый пройденный этаж вы получите 10 000 очков.",
            "На этажах 1–3 победа в указанном зале даёт печать и ещё 1 000 очков.",
            "Каждый пройденный этаж и каждая печать наносят по 1 ед. урона общему хранителю.",
            "За день учитываются лучший счёт и наибольший урон, даже из разных попыток. Если пройдёте хотя бы один этаж, получите бонус за скорость — 999 очков минус число тактов, но не меньше нуля."
        };
        for (int i = 0; i < watch.Order.Length; i++)
            briefing.Add($"{i + 1}. {Dungeon.Describe(watch.Order[i], i + 1).Name}", Tone.Gold);
        bool hasRun = campaign.Current != null;
        string label = !hasRun ? "Начать Дозор" : DailyWatch.Finished(campaign.Current!) ? "Открыть итог" : "Продолжить";
        var options = new List<Option> { new(label, Color: Tone.Teal) };
        if (hasRun) options.Add(new("Новая попытка"));
        int choice = menu.Choose(new Page($"Дозор · {watch.Day:dd.MM.yyyy}", options, _ => briefing));
        if (choice < 0 || choice == 1 && !menu.Confirm("Новая попытка", "Предыдущая попытка будет заменена. Продолжить её или отправить ещё раз будет нельзя.", "Начать"))
            return null;
        if (!hasRun || choice == 1) campaign.Start(alias, watch.HeroClass, watch.Seed, replace: hasRun);

        var run = campaign.Current!;
        void Status()
        {
            string target = run.Cleared < watch.Order.Length ? Dungeon.Describe(watch.Order[run.Cleared], run.Depth).Name : "Итог";
            menu.Warning = campaign.SaveError != null ? "Ошибка сохранения" :
                $"Дозор · {target} · печатей {watch.Score(run).Seals}/{DailyWatch.Target - 1}";
        }
        Status();
        var session = new Session(campaign, menu, Status, () => DailyWatch.Finished(run));
        while (!menu.Exiting && !session.Finished)
        {
            bool proceed = run.State switch
            {
                CampaignState.Camp => new CampScreen(session).Open(),
                CampaignState.Fighting => new BattleScreen(session).Open(),
                _ => throw new InvalidDataException("Не удалось продолжить Дозор с этого места. Проверьте файл через --check-save.")
            };
            if (!proceed) break;
        }
        if (!campaign.Flush()) throw new IOException("Не удалось сохранить попытку Дозора. Проверьте доступ к файлу и свободное место.");
        if (!session.Finished || menu.Exiting) return null;
        var score = watch.Score(run);
        menu.Warning = null;
        var summary = new Panel
        {
            { $"Этажей {score.Floors} · печатей {score.Seals} · тактов {score.Ticks}", Tone.Teal },
            { $"Очки {score.Points} · урон {score.Damage}", Tone.Gold },
            $"Имя для рейтинга · {alias}.",
            "На проверку уйдут дата, номер попытки и решения. Хроника останется у вас."
        };
        return menu.Confirm("Итог Дозора", summary, "Отправить решения") ? run : null;
    }
}

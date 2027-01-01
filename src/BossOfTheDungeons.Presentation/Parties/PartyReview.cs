using BossOfTheDungeons.Application.Journals;

namespace BossOfTheDungeons.Presentation.Parties;

internal static class PartyReview
{
    public static void Watch(PartyCampaign source, IReadOnlyList<int> positions, string title, Menu menu)
    {
        var cursor = new PartyReviewCursor(source);
        var room = (source.Battle ?? source.LastBattle!).Room;
        PartyBattle After(int row)
        {
            var run = cursor.Through(positions[row] + 1);
            return run.Battle ?? run.LastBattle!;
        }

        var rows = new List<Option> { new("До первого хода") };
        for (int i = 1; i < positions.Count; i++)
        {
            var order = cursor.OrderAt(positions[i]);
            rows.Add(new($"{order.Seat + 1} · {Describe(order, echo: false)}"));
        }
        Panel Details(int i)
        {
            var battle = After(i);
            var panel = new Panel();
            if (source.ReturnedAt(positions[i])) panel.Title("Возврат · молитва потрачена");
            else if (battle.Over) panel.Title(battle.Won ? "Победа отряда" : "Поражение отряда");
            else panel.Title($"Такт {battle.Round} · ход героя {battle.ActiveSeat + 1}");
            if (i == 0)
            {
                foreach (var enemy in battle.Enemies) panel.Add($"{enemy.Name} · {enemy.Health} жизни");
                PrayerScreen.Status(panel, battle.Prayer, battle.PrayerTriggered, battle.Over, battle.PrayerPayer);
            }
            PartyBattleView.Events(panel, battle, battle.Events);
            return panel;
        }

        var page = new Page(title, rows, Details)
        {
            Tag = "ТОЛЬКО ЧТЕНИЕ",
            Header = new Panel { Labels.BattleLocation(room) },
            Footer = rows.Count == 1 ? "Enter поле · [ ] текст · Esc назад" : "↑↓ ход  Enter итог  F прогноз  [ ] Esc",
            Shortcuts = [Key.F]
        };
        int selected = 0;
        while (!menu.Exiting)
        {
            var answer = Browse(menu, page, selected, source, i => positions[i]);
            selected = answer.Index;
            if (selected < 0) return;
            if (answer.Key == Key.F)
            {
                if (selected > 0) Preview(menu, cursor, positions[selected], recording: true);
            }
            else
            {
                var battle = After(selected);
                int viewer = selected == 0 ? battle.ActiveSeat ?? 0 : cursor.OrderAt(positions[selected]).Seat;
                Inspect(menu, PartyBattleView.Build(battle, viewer, recording: true));
            }
        }
    }

    public static void Open(PartyCampaign source, Menu menu)
    {
        var cursor = new PartyReviewCursor(source);
        var rows = new List<Option> { new("Состав отряда", Labels.Seed(source.Seed, compact: true)) };
        var rescues = new List<int>();
        // Once the party proposes entering the Echo, the next gate can only be a twin gate.
        int echoProposal = source.History.TakeWhile(d => d is not PartyDecision.Propose { Action: Decision.EnterEcho }).Count();
        for (int i = 0; i < source.History.Count; i++)
        {
            var decision = source.History[i];
            bool returned = source.ReturnedAt(i);
            if (returned || decision is PartyDecision.Revive or PartyDecision.Propose { Action.ChosenPrayer: not Prayer.None })
                rescues.Add(i + 1);
            rows.Add(new($"{decision.Seat + 1} · {Describe(decision, i > echoProposal)}", returned ? "Возврат" : ""));
        }
        Panel Details(int i)
        {
            var run = cursor.Through(i);
            var panel = new Panel();
            if (i > 0)
            {
                var order = source.History[i - 1];
                panel.Title($"№{i} · {run.Heroes[order.Seat].Name} · {Describe(order, i - 1 > echoProposal)}");
            }
            if (run.ReturnedAt(i - 1)) panel.Add("Возврат · молитва потрачена", Tone.Gold);
            if (run.Battle is { } battle)
                panel.Add($"Такт {battle.Round} · ход героя {battle.ActiveSeat + 1}", Tone.Teal);
            else if (run.State == CampaignState.Fallen) panel.Add("Отряд погиб", Tone.Red);
            else panel.Add($"Побед {run.Cleared} · Лидер {run.Leader + 1}", Tone.Teal);
            if (run.Pending is { } proposal)
                panel.Add($"Ждём ответа · {string.Join(", ", proposal.Waiting.Select(n => n + 1))}", Tone.Gold);
            for (int j = 0; j < run.Heroes.Count; j++)
            {
                var hero = run.Heroes[j];
                var member = run.Battle?.Members[j];
                panel.Add($"{j + 1} · {hero.Name} · {Labels.Class(hero.Class)}");
                panel.Hint(!run.Alive(j) ? "Пал" : member == null ? Labels.Wallet(hero) :
                    $"Жизнь {member.Life} · Барьер {member.Barrier} · Мана {member.Mana}");
            }
            return panel;
        }

        int selected = rows.Count - 1;
        var page = new Page("Разбор отряда", rows, Details)
        {
            Tag = "ТОЛЬКО ЧТЕНИЕ",
            Footer = rescues.Count == 0 ? "Enter итог · F прогноз · Esc назад" : "Enter итог · F прогноз · R спасение",
            Shortcuts = rescues.Count == 0 ? [Key.F] : [Key.F, Key.R]
        };
        while (!menu.Exiting)
        {
            var answer = Browse(menu, page, selected, source, i => i - 1);
            selected = answer.Index;
            if (selected < 0) return;
            if (answer.Key == Key.R)
            {
                selected = rescues.LastOrDefault(i => i < selected, rescues[^1]);
                continue;
            }
            if (answer.Key == Key.F)
            {
                if (selected > 0) Preview(menu, cursor, selected - 1, recording: false);
                continue;
            }
            Page detail;
            if (selected == 0)
                detail = PartyLobbyView.Build(source);
            else
            {
                int seat = source.History[selected - 1].Seat;
                var run = cursor.Through(selected);
                var fight = run.Pending?.Decision is PartyDecision.Revive or PartyDecision.Brace ? null :
                    run.Battle ?? (run.ResolvedCombat ? run.LastBattle : null);
                detail = fight != null ? PartyBattleView.Build(fight, seat) :
                    PartyCampView.Build(run, seat);
            }
            Inspect(menu, detail);
        }
    }

    private static (int Index, Key Key) Browse(Menu menu, Page page, int selected, PartyCampaign source, Func<int, int> position)
    {
        PartyPracticePoint? Point(int row)
        {
            int index = position(row);
            return index < 0 ? null : PartyPracticePoint.At(source, index);
        }
        var screen = page with
        {
            Shortcuts = [.. page.Shortcuts, Key.T, Key.G],
            Details = row =>
            {
                var panel = page.Details(row);
                if (Point(row) is { } point)
                    panel.Insert(0, new(point.CanContinue ? "T проба хода  G доиграть" : "T проба хода", Tone.Teal));
                return panel;
            }
        };
        while (true)
        {
            var answer = menu.Select(() => screen, selected);
            if (answer.Key is not (Key.T or Key.G)) return answer;
            selected = answer.Index;
            if (Point(selected) is { } point && (answer.Key == Key.T || point.CanContinue))
                PartyPracticeScreen.Open(point, answer.Key == Key.G, menu);
        }
    }

    private static void Preview(Menu menu, PartyReviewCursor cursor, int position, bool recording)
    {
        var order = cursor.OrderAt(position);
        if (order is PartyDecision.Act act)
            Inspect(menu, PartyBattleView.Build(cursor.Through(position).Battle!, act.Seat, new PartyCommand(act.Seat, act.Action), recording));
        else if (order is PartyDecision.Brace or PartyDecision.Revive)
            menu.Show("Прогноз · общее действие", PartyCampView.Summary(cursor.Through(position), order.Seat, order, null), "К записи");
    }

    internal static void Inspect(Menu menu, Page detail) => menu.Choose(detail with
    {
        Tag = "ТОЛЬКО ЧТЕНИЕ",
        Options = detail.Options.Select(option => option with { Blocked = null }).ToArray(),
        Footer = "↑↓ просмотр · [ ] текст · Esc назад"
    });

    private static string Describe(PartyDecision decision, bool echo) => decision switch
    {
        PartyDecision.Act turn => Labels.ActionName(turn.Action),
        PartyDecision.Personal order => PartyOrderLabel.Describe(order.Action, echo),
        PartyDecision.Revive rescue => $"{Rescues.Name(rescue.Item)} → {rescue.To + 1}",
        PartyDecision.Brace brace => $"Щит к щиту → {brace.Partner + 1}",
        PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int payer } proposal =>
            $"{PartyOrderLabel.Describe(proposal.Action, echo)} · платит герой {payer + 1}",
        PartyDecision.Propose proposal when proposal.Action.ChosenPrayer != Prayer.None =>
            $"{PartyOrderLabel.Describe(proposal.Action, echo)} · {Prayers.Name(proposal.Action.ChosenPrayer)} · Герой {proposal.Payer + 1}",
        PartyDecision.Propose proposal => $"Предложение · {PartyOrderLabel.Describe(proposal.Action, echo)}",
        PartyDecision.Confirm vote => $"За предложение №{vote.Proposal}",
        PartyDecision.Decline vote => $"Отказ от предложения №{vote.Proposal}",
        PartyDecision.PassLead transfer => $"Лидерство → {transfer.To + 1}",
        PartyDecision.OfferGift gift => $"Подарок №{gift.ItemId} → {gift.To + 1}",
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };
}

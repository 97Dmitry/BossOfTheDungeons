namespace BossOfTheDungeons.Presentation.Parties;

// Rebuild a prefix of accepted decisions. No vote is cancelled or accepted during inspection.
internal static class PartyReview
{
    public static void Open(PartyCampaign source, Menu menu)
    {
        PartyCampaign? cursor = null;
        PartyCampaign ReplayThrough(int count)
        {
            if (count == source.History.Count) return source;
            if (cursor == null || cursor.History.Count > count)
                cursor = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
            while (cursor.History.Count < count)
            {
                var decision = source.History[cursor.History.Count];
                if (!cursor.Play(decision.Seat, decision))
                    throw new InvalidDataException("Не удалось восстановить историю отряда.");
            }
            return cursor;
        }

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
            var run = ReplayThrough(i);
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
            var answer = menu.Select(() => page, selected);
            selected = answer.Index;
            if (selected < 0) return;
            if (answer.Key == Key.R)
            {
                selected = rescues.LastOrDefault(i => i < selected, rescues[^1]);
                continue;
            }
            var order = selected == 0 ? null : source.History[selected - 1];
            int seat = order?.Seat ?? 0;
            Page detail;
            if (answer.Key == Key.F)
            {
                if (order is not PartyDecision.Act act) continue;
                detail = PartyBattleView.Build(ReplayThrough(selected - 1).Battle!, seat, new PartyCommand(seat, act.Action));
            }
            else if (selected == 0)
                detail = PartyLobbyView.Build(new PartyLobby(source), seat, readOnly: true);
            else
            {
                var run = ReplayThrough(selected);
                var fight = run.Pending?.Decision is PartyDecision.Revive or PartyDecision.Brace ? null :
                    run.Battle ?? (run.ResolvedCombat ? run.LastBattle : null);
                detail = fight != null ? PartyBattleView.Build(fight, seat) :
                    new PartyCampView(run, seat, readOnly: true).Page;
            }
            menu.Choose(detail with
            {
                Tag = "ТОЛЬКО ЧТЕНИЕ",
                Options = detail.Options.Select(option => option with { Blocked = null }).ToArray(),
                Footer = "↑↓ просмотр · [ ] текст · Esc назад"
            });
        }
    }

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

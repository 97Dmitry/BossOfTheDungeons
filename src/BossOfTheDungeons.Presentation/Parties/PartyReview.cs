namespace BossOfTheDungeons.Presentation.Parties;

// Rebuild a prefix of accepted decisions. No vote is cancelled or accepted during inspection.
internal static class PartyReview
{
    public static void Open(PartyCampaign source, Menu menu)
    {
        PartyCampaign? cursor = null;
        PartyCampaign At(int count)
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
        for (int i = 0; i < source.History.Count; i++)
        {
            var decision = source.History[i];
            bool returned = source.ReturnedAt(i);
            if (returned || decision is PartyDecision.Revive or PartyDecision.Propose { Action.ChosenPrayer: not Prayer.None })
                rescues.Add(i + 1);
            rows.Add(new($"{decision.Seat + 1} · {Describe(decision)}", returned ? "Возврат" : ""));
        }
        Panel Details(int i)
        {
            var run = At(i);
            var panel = new Panel();
            if (i > 0)
            {
                var order = source.History[i - 1];
                panel.Title($"№{i} · {run.Heroes[order.Seat].Name} · {Describe(order)}");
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
                detail = PartyBattleView.Build(At(selected - 1).Battle!, seat, new PartyCommand(seat, act.Action));
            }
            else if (selected == 0)
                detail = PartyLobbyView.Build(new PartyLobby(source), seat, readOnly: true);
            else
            {
                var run = At(selected);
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

    private static string Describe(PartyDecision decision) => decision switch
    {
        PartyDecision.Act d => Labels.ActionName(d.Action),
        PartyDecision.Personal d => Describe(d.Action),
        PartyDecision.Revive d => $"{Rescues.Name(d.Item)} → {d.To + 1}",
        PartyDecision.Brace d => $"Щит к щиту → {d.Partner + 1}",
        PartyDecision.Propose d when d.Action.ChosenPrayer != Prayer.None =>
            $"{Describe(d.Action)} · {Prayers.Name(d.Action.ChosenPrayer)} · Герой {d.Payer + 1}",
        PartyDecision.Propose d => $"Предложение · {Describe(d.Action)}",
        PartyDecision.Confirm d => $"За предложение №{d.Proposal}",
        PartyDecision.Decline d => $"Отказ от предложения №{d.Proposal}",
        PartyDecision.PassLead d => $"Лидерство → {d.To + 1}",
        PartyDecision.OfferGift d => $"Подарок №{d.ItemId} → {d.To + 1}",
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };

    private static string Describe(Decision decision) => decision switch
    {
        Decision.Enter { Route: Route.Boss } => "Врата",
        Decision.Enter d => Dungeon.Describe(d.Route, 1).Name,
        Decision.EnterEcho => "Вход в Эхо",
        Decision.OpenAtlas => "Открыть Атлас",
        Decision.Venture d => Atlas.Describe(d.District).Name + (d.Peril ? " · Пролом" : " · Дозор"),
        Decision.Trial d => $"Испытание · {Atlas.Describe(d.District).Name}",
        Decision.Extract => "Возвращение с добычей",
        Decision.LearnAtlas d => AtlasScreen.TalentName(d.Talent),
        Decision.RefundAtlas => "Сброс дерева Атласа",
        Decision.Sign => "Контракт",
        Decision.Cache choice => choice.Open ? "Осмотреть тайник" : "Пройти мимо тайника",
        Decision.Bargain deal => deal.Accept ? "Обмен с путником" : "Отказаться от обмена",
        Decision.Testimony order => GateStory.Label(order),
        Decision.Rest => "Отдых",
        Decision.BuyPrayer d => $"Покупка · {Prayers.Name(d.Prayer)}",
        Decision.BuyRescue d => $"Покупка · {Rescues.Name(d.Item)}",
        Decision.BuySkill d => $"Покупка · {Skill.Get(d.Skill).Name}",
        Decision.SetSkill d => Skill.Get(d.Skill).Name,
        Decision.Learn d => Talents.Describe(d.Talent).Name,
        Decision.Specialize d => Talents.Describe(d.Path).Name,
        Decision.Attune d => Auras.Describe(d.Aura).Name,
        Decision.SwitchSkills => "Смена набора",
        Decision.Buy => "Лавка",
        Decision.Trade d => d.Salvage ? "Разбор" : "Продажа",
        Decision.Equip or Decision.Unequip => "Снаряжение",
        Decision.Forge or Decision.Refine or Decision.Temper or Decision.Transfer => "Кузня",
        _ => "Подготовка"
    };
}

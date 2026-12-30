namespace BossOfTheDungeons.Presentation.Parties;

// Keep the rendered proposal and both replies together. A delayed keypress can only
// refer to the displayed number, even if the leader has since changed the route.
internal sealed class PartyCampView
{
    private readonly Dictionary<int, PartyDecision> _actions = [];

    public Page Page { get; }
    public PartyDecision? Reply(int choice) => _actions.GetValueOrDefault(choice);

    public PartyCampView(PartyCampaign run, int viewer, bool readOnly = false)
    {
        var proposal = run.Pending;
        var entry = proposal?.Decision as PartyDecision.Propose;
        var room = entry?.Action switch
        {
            Decision.Enter floor => run.Scout(floor.Route),
            Decision.Venture or Decision.Trial => run.Scout(run.Leader, entry.Action),
            _ => null
        };
        var summary = Summary(run, proposal?.Decision, room);
        var options = new List<Option>();
        var pages = new List<Panel>();
        var header = new Panel
        {
            { $"Вы · Герой {viewer + 1}   Лидер · Герой {run.Leader + 1}", Tone.Teal }
        };
        if (proposal != null)
            header.Add($"Ждём ответ · {string.Join(", ", proposal.Waiting.Select(i => i + 1))}", Tone.Gold);
        if (proposal != null && !readOnly)
        {
            bool asked = proposal.Required.Contains(viewer);
            if (proposal.Waiting.Contains(viewer)) _actions.Add(0, new PartyDecision.Confirm(viewer, proposal.Number));
            if (asked || proposal.Decision.Seat == viewer) _actions.Add(1, new PartyDecision.Decline(viewer, proposal.Number));
            options.Add(new("Подтвердить", "", Tone.Green,
                _actions.ContainsKey(0) ? null : asked ? "Голос учтён." : "Решает получатель."));
            options.Add(new("Отказаться", "", Tone.Red, !_actions.ContainsKey(1) ? "Только участники предложения." : null));
            pages.Add(summary);
            pages.Add(summary);
        }
        else
        {
            options.Add(proposal == null
                ? new("Отряд", "", Tone.Gold, "Общих предложений нет.", "·")
                : new("Условия", "", Tone.Gold));
            pages.Add(summary);
        }

        for (int i = 0; i < run.Heroes.Count; i++)
        {
            var hero = run.Heroes[i];
            string state = !run.Alive(i) ? "пал" : proposal?.Waiting.Contains(i) == true ? "ждём"
                : proposal?.Confirmed.Contains(i) == true ? "готов" : $"ур. {hero.Level}";
            options.Add(new($"Герой {i + 1} {hero.Name}", state, Tone.Teal, Labels.Identity(hero), "·"));
            var personal = room?.Visit != null && i != run.Leader ? run.Scout(i, entry!.Action) : room;
            pages.Add(Personal(run, i, entry?.Action, personal));
        }
        if (proposal == null && !readOnly && run.Alive(viewer))
        {
            var rescue = run.Battle == null ? Rescue.Seal : Rescue.Spark;
            for (int i = 0; i < run.Heroes.Count; i++)
            {
                var request = new PartyDecision.Revive(viewer, i, rescue);
                if (run.Preview(request) is not { } result) continue;
                _actions.Add(options.Count, request);
                string name = rescue == Rescue.Spark ? "Искра" : "Печать";
                options.Add(new($"{name} → {i + 1} {run.Heroes[i].Name}", $"+{result.Life} Ж", Tone.Green));
                pages.Add(Summary(run, request, null));
            }
        }
        if (proposal == null && !readOnly && run.State == CampaignState.Camp &&
            run.Depth >= Prayers.UnlockDepth && run.Alive(viewer))
        {
            foreach (var offer in PrayerScreen.Offers(run.Heroes[viewer], run.Shops[viewer]))
            {
                if (offer.Row.Blocked == null)
                    _actions.Add(options.Count, new PartyDecision.Personal(viewer, offer.Purchase));
                options.Add(offer.Row);
                offer.Details.Hint("Enter — купить за своё золото.");
                pages.Add(offer.Details);
            }
        }
        string title = proposal == null ? "Сводка отряда" : $"Предложение №{proposal.Number}";
        Page = new Page(title, options, i => pages[i]) { Header = header, Tag = Labels.Seed(run.Seed) };
    }

    internal static Panel Summary(PartyCampaign run, PartyDecision? decision, Dungeon? room)
    {
        var panel = new Panel();
        switch (decision)
        {
            case PartyDecision.Revive request:
                RevivalTerms(panel, run, request);
                break;
            case PartyDecision.PassLead pass:
                panel.Title($"Лидерство · Герой {pass.Seat + 1} → Герой {pass.To + 1}");
                panel.Hint("После смены лидера хост и очередь боя останутся прежними.");
                break;
            case PartyDecision.OfferGift gift:
                var item = run.Gift(gift.Seat, gift.ItemId)!;
                var recipient = run.Heroes[gift.To];
                panel.Title($"Подарок · Герой {gift.Seat + 1} → Герой {gift.To + 1}");
                panel.AddRange(GearInfo.Compare(recipient, item, recipient.Inventory.PreferredSlot(item)));
                panel.Hint($"Предмет №{gift.ItemId}. Повторная передача невозможна.");
                break;
            case PartyDecision.Propose { Action: Decision.Enter } when room != null:
                panel.Title($"{Labels.Encounter(room)} · {Labels.Hall(room)}");
                Risks(panel, room);
                panel.Add("Каждому вошедшему", Tone.Gold);
                panel.AddRange(Labels.Prize(room));
                break;
            case PartyDecision.Propose { Action: Decision.Sign sign }:
                panel.Title($"Контракт · {ContractScreen.Name(sign.Kind)}");
                panel.Add($"Каждый участник заплатит {EchoContract.Price} оск.", Tone.Gold);
                panel.Add(ContractScreen.Rule(sign.Kind));
                panel.Hint("Нарушение условий одним героем срывает контракт для всех.");
                break;
            case PartyDecision.Propose { Action: Decision.EnterEcho }:
                panel.Title("Войти в Эхо · этажи 17–24");
                break;
            case PartyDecision.Propose { Action: Decision.OpenAtlas }:
                panel.Title("Открыть Атлас Изнанки");
                break;
            case PartyDecision.Propose { Action: Decision.LearnAtlas learn }:
                panel.Title($"Дерево Атласа · {AtlasScreen.TalentName(learn.Talent)}");
                panel.Add("Стоимость · 1 общее очко");
                break;
            case PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int payer }:
                panel.Title("Сбросить общее дерево Атласа");
                panel.Add($"Герой {payer + 1} платит {Atlas.RefundPrice} золота", Tone.Gold);
                panel.Hint($"Останется · {run.Heroes[payer].Gold - Atlas.RefundPrice} золота");
                break;
            case PartyDecision.Propose { Action: Decision.Extract }:
                panel.Title("Выйти с добычей в убежище");
                panel.Add("Каждый получит свою добычу, включая павших.");
                break;
            case PartyDecision.Propose when room?.Visit is { } visit:
                panel.Title(Labels.Encounter(room));
                panel.Add(visit.Trial ? "Испытание" : Labels.AtlasRoute(visit.Route));
                panel.Add($"{(visit.Peril ? "Пролом" : "Дозор")} · тревога {visit.Alarm}/{Atlas.MaxAlarm}", Tone.Ember);
                if (visit.Peril)
                    panel.Add($"Каждый {Crossing.WaveInterval}-й такт волна отнимает {Crossing.WavePercent}% жизни. Защита действует только на себя.");
                if (visit.Route.Direct && visit.Ruler && run.Atlas!.Has(AtlasTalent.Recovery))
                    panel.Add($"Перед боем +{AtlasRoute.DirectRecovery}% жизни", Tone.Green);
                Risks(panel, room);
                break;
            case null when run.Atlas != null:
                panel.Title($"Атлас · круг {run.Atlas.Rank} · печати {run.Atlas.Seals.Count}/3");
                panel.Add($"Тревога {run.Atlas.Alarm}/{Atlas.MaxAlarm} · очки дерева {run.Atlas.Points}");
                break;
            default:
                panel.Title(Labels.Floor(run.DisplayDepth));
                panel.Hint("Опыт за победу получают все. Личная добыча достанется каждому, кто вошёл в бой живым.");
                panel.Hint("Павший решает только своё возвращение. При гибели всех спасает только заранее выбранная молитва о возврате.");
                break;
        }
        if (room != null && decision is PartyDecision.Propose proposal)
        {
            var cost = new Panel();
            PrayerScreen.Proposal(cost, run, proposal);
            panel.InsertRange(1, cost);
        }
        if (run.Atlas?.Active != null)
        {
            panel.Title("Под риском · добыча вылазки");
            for (int i = 0; i < run.Heroes.Count; i++)
            {
                var cargo = run.Cargo[i];
                panel.Add($"Герой {i + 1} · {cargo.Gold} з. · {cargo.Shards} оск. · вещей {cargo.Drops.Length}");
            }
        }
        return panel;
    }

    private static void RevivalTerms(Panel panel, PartyCampaign run, PartyDecision.Revive request)
    {
        var owner = run.Heroes[request.Seat];
        var target = run.Heroes[request.To];
        var revival = run.Preview(request)!;
        var before = revival.Before;
        var after = revival.After;
        panel.Title($"{Rescues.Name(request.Item)} · −1");
        panel.Add($"{request.Seat + 1} {owner.Name} → {request.To + 1} {target.Name}", Tone.Teal);
        panel.Add($"Вернётся с жизнью {revival.Life}/{after.Life}", Tone.Green);
        if (request.Item == Rescue.Spark)
        {
            var member = run.Battle!.Members[request.To];
            panel.Add("Цена · один ход и Искра. Штрафа нет.");
            panel.Add("Без ран, барьера и готовности. Один подъём за бой.");
            panel.Add($"Мана {member.Mana} · фляга {member.Flasks}");
        }
        else
        {
            panel.Add($"Штраф до конца похода у героя {request.To + 1} · Печать №{revival.Resurrections}", Tone.Red);
            panel.Add($"Сила {before.Strength} → {after.Strength} · Ловкость {before.Dexterity} → {after.Dexterity}");
            panel.Add($"Интеллект {before.Intelligence} → {after.Intelligence} · жизнь {before.Life} → {after.Life}");
            panel.Add($"Мана {before.Mana} → {after.Mana} · резерв {before.ReservedMana} → {after.ReservedMana}");
            panel.Add($"Крит {before.CriticalChance} → {after.CriticalChance}%");
            panel.Add($"Защита от магии {before.Defense.Magic} → {after.Defense.Magic}%");
            panel.Add($"Защита от хаоса {before.Defense.Chaos} → {after.Defense.Chaos}%");
            if (target.ActiveSet.Aura == Aura.Challenge &&
                run.Heroes.Any(hero => hero.Alive && hero.ActiveSet.Aura == Aura.Challenge))
                panel.Add("У двух героев «Вызов». До входа смените ауру или набор.", Tone.Red);
        }
        panel.Hint($"Останется у героя {request.Seat + 1} · {owner.Count(request.Item) - 1}. Нужно согласие обоих.");
    }

    private static void Risks(Panel panel, Dungeon room)
    {
        foreach (var hazard in room.Hazards)
        {
            var rule = Dungeon.Describe(hazard);
            panel.Add($"{rule.Name} · {rule.Effect}", Tone.Red);
        }
        foreach (var enemy in room.Enemies)
            panel.Add($"{enemy.Name} · жизнь {enemy.Health} · сила {enemy.Strength} · И {TacticalInfo.Speed(enemy.Initiative)}", Tone.Copper);
    }

    private static Panel Personal(PartyCampaign run, int seat, Decision? action, Dungeon? room)
    {
        var hero = run.Heroes[seat];
        // A fallen member's campaign health is not committed until the fight
        // ends. Use the same live values as the battlefield during a spark vote.
        if (run.Battle is { } battle)
        {
            var current = PartyBattleView.Hero(battle, seat);
            current.Add($"Искры {hero.Count(Rescue.Spark)} · Печати {hero.Count(Rescue.Seal)}", Tone.Teal);
            return current;
        }
        var panel = Labels.Overview(hero);
        if (hero.Resurrections > 0) panel.Add($"Печатей воскрешения применено · {hero.Resurrections}", Tone.Red);
        panel.Add($"Искры {hero.Count(Rescue.Spark)} · Печати {hero.Count(Rescue.Seal)}", Tone.Teal);
        panel.Add($"Набор {hero.ActiveSet.Number} · {Auras.Describe(hero.ActiveSet.Aura).Name}", Tone.Teal);
        if (run.Depth >= Prayers.UnlockDepth && run.Alive(seat)) PrayerScreen.Stock(panel, hero);
        if (run.Contracts[seat] is { } contract)
        {
            panel.Add(ContractScreen.Status(contract), Tone.Violet);
            if (action is Decision.Enter route && contract.BreaksOn(route.Route))
                panel.Add("Повтор зала сорвёт контракт.", Tone.Red);
        }
        if (room != null && action is Decision.Enter)
        {
            if (run.Alive(seat)) panel.AddRange(Labels.Prize(room, column: true));
            else panel.Hint($"Только опыт · {Rewards.Guaranteed(room).Experience}");
        }
        if (action is Decision.Sign sign && run.Offer(seat, sign) is { } offer)
        {
            panel.Add($"Взнос · {EchoContract.Price} оск. · останется {hero.Shards - EchoContract.Price}", Tone.Gold);
            panel.AddRange(GearInfo.Describe(offer.Reward));
        }
        if (run.Atlas != null)
        {
            panel.Add($"Оберег · {Keepsakes.Describe(hero.Keepsake).Name}");
            if (run.Atlas.Active != null) Loot(panel, "Под риском", run.Cargo[seat]);
            if (room?.Visit is { } crossing)
            {
                Loot(panel, "За победу", crossing.Prize);
                if (crossing.Prize.HealPercent > 0) panel.Add($"Лечение {crossing.Prize.HealPercent}%", Tone.Green);
            }
            if (run.LastReturns[seat] is { } trip)
                Loot(panel, trip.Kind == ReturnKind.Lost ? "Потеряно" : "Вывезено", trip.Cargo);
        }
        else if (run.LastRewards[seat] is { } prize) Loot(panel, "Последняя награда", prize);
        return panel;
    }

    private static void Loot(Panel panel, string label, Rewards reward)
    {
        panel.Title($"{label} · {reward.Gold} з. · {reward.Shards} оск.");
        foreach (var rescue in reward.RescueItems) panel.Add(Rescues.Name(rescue), Tone.Green);
        foreach (var item in reward.Drops) panel.AddRange(GearInfo.Describe(item));
        foreach (var id in reward.Trophies) panel.Add($"Страница · {Skill.Get(id).Name}", Tone.Violet);
        EssenceScreen.Drops(panel, reward);
    }
}

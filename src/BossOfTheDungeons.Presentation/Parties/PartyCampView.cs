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
        var summary = Summary(run, viewer, proposal?.Decision, room);
        var options = new List<Option>();
        var pages = new List<Panel>();
        var header = new Panel
        {
            { $"Вы · Герой {viewer + 1}   Лидер · Герой {run.Leader + 1}", Tone.Teal }
        };
        if (proposal != null)
            header.Add($"Ждём ответа · {string.Join(", ", proposal.Waiting.Select(i => i + 1))}", Tone.Gold);
        if (proposal != null && !readOnly)
        {
            bool asked = proposal.Required.Contains(viewer);
            if (proposal.Waiting.Contains(viewer)) _actions.Add(0, new PartyDecision.Confirm(viewer, proposal.Number));
            if (asked || proposal.Decision.Seat == viewer) _actions.Add(1, new PartyDecision.Decline(viewer, proposal.Number));
            options.Add(new("Подтвердить", "", Tone.Green,
                _actions.ContainsKey(0) ? null : asked ? "Вы уже дали согласие." : "Решает получатель."));
            options.Add(new("Отказаться", "", Tone.Red, !_actions.ContainsKey(1) ? "Вы не участвуете в голосовании." : null));
            pages.Add(summary);
            pages.Add(summary);
        }
        else
        {
            options.Add(proposal == null
                ? new("Отряд", "", Tone.Gold, "Пока никто ничего не предложил.", "·")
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
                var pair = new PartyDecision.Brace(viewer, i);
                if (run.Preview(pair) is { } plan)
                {
                    _actions.Add(options.Count, pair);
                    options.Add(new($"Щит к щиту · {run.Heroes[i].Name}", $"по {plan.Cost} м.", Tone.Teal));
                    pages.Add(Summary(run, viewer, pair, null));
                }
                var request = new PartyDecision.Revive(viewer, i, rescue);
                if (run.Preview(request) is not { } result) continue;
                _actions.Add(options.Count, request);
                string name = rescue == Rescue.Spark ? "Искра" : "Печать";
                options.Add(new($"{name} → {i + 1} {run.Heroes[i].Name}", $"+{result.Life} Ж", Tone.Green));
                pages.Add(Summary(run, viewer, request, null));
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
        Page = new Page(title, options, i => pages[i])
        {
            Header = header,
            Tag = Labels.Seed(run.Seed),
            Aside = i => pages[i] == summary ? entry?.Action switch
            {
                Decision.Cache => Illustrations.Well,
                Decision.Bargain when run.Trade is { } offer => Illustrations.Traveller(offer),
                Decision.Enter { Route: Route.Secret } when room != null => Illustrations.Target(room.Enemies[0]),
                _ => null
            } : null
        };
    }

    internal static void Map(Panel panel, PartyCampaign run)
    {
        int depth = run.DisplayDepth;
        int gate = ((depth - 1) / Dungeon.BossInterval + 1) * Dungeon.BossInterval;
        panel.Title($"Пройдено этажей {run.Cleared} · врата {gate} · {Dungeon.Gate(run.Seed, depth)}");
        if (run.Story.LastOrDefault() is { } page)
        {
            if (page.Options.Length > 0) panel.Add($"{NameScreen.Title} · {page.Speaker} ждёт ответа до боя.", Tone.Gold);
            else if (run.Cleared == page.Floor || depth == page.Floor)
                panel.Add($"{page.Speaker} · {page.Dialogue}", Tone.Teal);
        }
        if (run.Cache is { } cache)
        {
            panel.Add($"{CampCache.Name} · каждому живому герою {cache.Shards} оск. за {cache.Price} з.", Tone.Copper);
            panel.Hint($"Осмотр откроет тайный проход на этаже {Dungeon.SecretDepth}.");
            if (!run.CanProposeCache(false)) panel.Hint("Место в журнале оставлено на бой.");
            else if (!run.CanProposeCache(true)) panel.Hint("Кому-то в отряде не хватает золота.");
        }
        else if (depth == CampCache.Floor && run.CacheResult is { } result)
            panel.Hint(result.Opened == true ? $"Тайник открыт · по {result.Shards} оск." : "Отряд прошёл мимо тайника.");
        if (run.Trade is { } trade)
        {
            panel.Add($"{trade.Name} · каждому живому герою · {trade.Terms}", Tone.Copper);
            if (!run.CanProposeTrade(false)) panel.Hint("Место в журнале оставлено на бой.");
            else if (!run.CanProposeTrade(true))
                panel.Hint(trade.Gold < 0 ? "Кому-то в отряде не хватает золота." : "Кому-то в отряде не хватает осколков.");
            if (!run.SecretUnlocked) panel.Hint($"Обмен откроет тайный проход на этаже {Dungeon.SecretDepth}.");
        }
        else if (depth == CampTrade.Floor && run.TradeResult is { } deal)
            panel.Hint(deal.Accepted == true ? $"Обмен состоялся · {deal.Terms}" : "Отряд отказался от обмена.");
        if (run.SecretUnlocked && depth <= Dungeon.SecretDepth)
            panel.Add($"Тайный проход · этаж {Dungeon.SecretDepth} · {Dungeon.Describe(Route.Secret, Dungeon.SecretDepth).Name}", Tone.Teal);
        foreach (var route in run.Routes)
        {
            var reward = Rewards.Guaranteed(run.Scout(route));
            string name = Dungeon.Describe(route, depth).Name;
            panel.Add($"{name} · {reward.Gold} з. · {reward.Experience} опыта · {reward.Shards} оск. · лечение {reward.HealPercent}%");
        }
        panel.Hint($"Лагерь · отдых {run.RestPrice} з. · лавка · кузня");
    }

    private static void VisitBalance(Panel panel, PartyCampaign run, int seat, int gold, int shards)
    {
        var hero = run.Heroes[seat];
        panel.Add(run.Alive(seat)
            ? $"У вас будет {hero.Gold + gold} з. · {hero.Shards + shards} оск."
            : "Павшие не платят и не получают награду.");
    }

    internal static Panel Summary(PartyCampaign run, int viewer, PartyDecision? decision, Dungeon? room)
    {
        var panel = new Panel();
        switch (decision)
        {
            case PartyDecision.Brace pair when run.Preview(pair) is { } plan:
                string actor = run.Heroes[plan.Seat].Name, partner = run.Heroes[plan.Partner].Name;
                panel.Title($"Щит к щиту · по {plan.Cost} м. с каждого");
                panel.Add($"{actor} · барьер +{plan.ActorBarrier} · тратит ход", Tone.Teal);
                panel.Add($"{partner} · барьер +{plan.PartnerBarrier} · сохраняет очередь", Tone.Teal);
                panel.Hint($"Мана спишется, когда {partner} подтвердит предложение. Отказ бесплатный.");
                break;
            case PartyDecision.Revive request:
                RevivalTerms(panel, run, request);
                break;
            case PartyDecision.PassLead pass:
                panel.Title($"Лидерство · Герой {pass.Seat + 1} → Герой {pass.To + 1}");
                panel.Hint("Лидер выбирает маршрут. Хост и порядок ходов останутся прежними.");
                break;
            case PartyDecision.OfferGift gift:
                var item = run.Gift(gift.Seat, gift.ItemId)!;
                var recipient = run.Heroes[gift.To];
                panel.Title($"Подарок · Герой {gift.Seat + 1} → Герой {gift.To + 1}");
                panel.AddRange(GearInfo.Compare(recipient, item, recipient.Inventory.PreferredSlot(item)));
                panel.Hint($"Предмет №{gift.ItemId} можно подарить только один раз.");
                break;
            case PartyDecision.Propose { Action: Decision.Enter } when room != null:
                panel.Title($"{Labels.Encounter(room)} · {Labels.Hall(room)}");
                if (run.Cache != null) panel.Add("При входе отряд пройдёт мимо тайника.", Tone.Ember);
                if (run.Trade != null)
                    panel.Add(run.SecretUnlocked ? "Вход закроет обмен с путником." :
                        "Вход закроет обмен и тайный проход.", Tone.Ember);
                if (room.Route == Route.Secret)
                {
                    panel.Add("У Сборщика долгов две фазы боя. Победа откроет седьмой этаж. На восьмом вас по-прежнему ждёт Вдова моста.", Tone.Ember);
                    if (room.Enemies[0].Type.Warning is { } warning) panel.Add(warning, Tone.Copper);
                }
                else if (room.Depth == Dungeon.SecretDepth && run.SecretUnlocked)
                    panel.Add("После победы сюда не вернуться. Тайный проход останется позади.", Tone.Ember);
                Risks(panel, room);
                panel.Add("За победу каждому, кто вступил в бой", Tone.Gold);
                panel.AddRange(Labels.Prize(room));
                break;
            case PartyDecision.Propose { Action: Decision.Testimony order }:
                var page = run.Story[^1];
                var answer = page.Options.Single(option => option.Order == order);
                panel.Title($"{page.Title} · {answer.Label}");
                panel.Add(answer.Consequence, Tone.Copper);
                panel.Hint("Решают все живые герои. Изменить ответ нельзя.");
                panel.Add($"{page.Speaker} · {page.Dialogue}", Tone.Teal);
                break;
            case PartyDecision.Propose { Action: Decision.Cache choice } when run.Cache is { } cache:
                panel.Title(CampCache.Name);
                panel.Add(choice.Open
                    ? $"Каждый живой герой заплатит {cache.Price} з. и получит {cache.Shards} оск."
                    : "Пройти мимо без затрат. Вернуться к тайнику не получится.", Tone.Copper);
                if (choice.Open)
                {
                    VisitBalance(panel, run, viewer, -cache.Price, cache.Shards);
                    panel.Add($"Осмотр откроет отряду тайный проход на этаже {Dungeon.SecretDepth}.", Tone.Teal);
                }
                panel.Hint("Нужно согласие всех живых героев. Отмена сохраняет тайник.");
                break;
            case PartyDecision.Propose { Action: Decision.Bargain deal } when run.Trade is { } trade:
                panel.Title(trade.Name);
                panel.Add(deal.Accept ? $"Каждому живому герою · {trade.Terms}" :
                    "Пройти мимо без затрат. Вернуться к обмену не получится.", Tone.Copper);
                if (deal.Accept) VisitBalance(panel, run, viewer, trade.Gold, trade.Shards);
                if (run.SecretUnlocked) panel.Add("Отряд уже знает тайный проход. Он останется открытым.", Tone.Teal);
                else if (deal.Accept) panel.Add($"Обмен откроет отряду тайный проход на этаже {Dungeon.SecretDepth}.", Tone.Teal);
                else panel.Add("Тайный проход останется закрыт.", Tone.Ember);
                panel.Hint("Нужно согласие всех живых героев. Отмена сохраняет предложение.");
                panel.Add(trade.Story);
                break;
            case PartyDecision.Propose { Action: Decision.Sign sign }:
                panel.Title($"Контракт · {ContractScreen.Name(sign.Kind)}");
                panel.Add($"Каждый живой герой заплатит {EchoContract.Price} оск.", Tone.Gold);
                panel.Add(ContractScreen.Rule(sign.Kind));
                panel.Hint("Если один герой нарушит условия, весь отряд лишится награды за контракт.");
                break;
            case PartyDecision.Propose { Action: Decision.EnterEcho }:
                panel.Title("Войти в Эхо · этажи 17–24");
                break;
            case PartyDecision.Propose { Action: Decision.OpenAtlas }:
                panel.Title("Открыть Атлас Изнанки");
                break;
            case PartyDecision.Propose { Action: Decision.LearnAtlas learn }:
                panel.Title($"Дерево Атласа · {AtlasScreen.TalentName(learn.Talent)}");
                panel.Add("Отряд потратит 1 очко Атласа.");
                break;
            case PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int payer }:
                panel.Title("Сбросить таланты Атласа у всего отряда");
                panel.Add($"Герой {payer + 1} платит {Atlas.RefundPrice} золота", Tone.Gold);
                panel.Hint($"Останется · {run.Heroes[payer].Gold - Atlas.RefundPrice} золота");
                break;
            case PartyDecision.Propose { Action: Decision.Extract }:
                panel.Title("Вернуться с добычей в убежище");
                panel.Add("Каждый получит свою добычу, даже если пал в бою.");
                break;
            case PartyDecision.Propose when room?.Visit is { } visit:
                panel.Title(Labels.Encounter(room));
                panel.Add(visit.Trial ? "Испытание" : Labels.AtlasRoute(visit.Route));
                panel.Add($"{(visit.Peril ? "Пролом" : "Дозор")} · тревога {visit.Alarm}/{Atlas.MaxAlarm}", Tone.Ember);
                if (visit.Peril)
                    panel.Add($"Каждый {Crossing.WaveInterval}-й такт волна наносит каждому герою урон в {Crossing.WavePercent}% от его максимума жизни. Защита спасает только самого героя, а срыв в этот такт спасает весь отряд.");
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
                if (run.State == CampaignState.Camp && run.Atlas == null) Map(panel, run);
                panel.Hint("За пройденный этаж опыт получат все. Добыча положена каждому участнику боя, даже павшему.");
                panel.Hint("Павший голосует только за своё воскрешение. Если погибнут все, отряд спасёт лишь выбранная до боя молитва «О возврате».");
                break;
        }
        if (room != null && decision is PartyDecision.Propose proposal)
        {
            var cost = new Panel();
            PrayerScreen.Proposal(cost, run, proposal);
            panel.InsertRange(1, cost);
            if (proposal.Action is Decision.Enter && run.Story.LastOrDefault() is { Options.Length: > 0 } meeting)
                panel.Insert(1, new($"«{meeting.Title}» · отряд пройдёт мимо. Вернуться к выбору нельзя.", Tone.Ember));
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
        panel.Add($"После воскрешения · жизнь {revival.Life}/{after.Life}", Tone.Green);
        if (request.Item == Rescue.Spark)
        {
            var member = run.Battle!.Members[request.To];
            panel.Add("Цена · один ход и Искра. Штрафа нет.");
            panel.Add("Раны, барьер и готовность исчезнут. Искра поднимает каждого героя лишь раз за бой.");
            panel.Add($"Мана {member.Mana} · фляга {member.Flasks}");
        }
        else
        {
            panel.Add($"Штраф до конца похода · герой {request.To + 1} · Печать №{revival.Resurrections}", Tone.Red);
            panel.Add($"Сила {before.Strength} → {after.Strength} · Ловкость {before.Dexterity} → {after.Dexterity}");
            panel.Add($"Интеллект {before.Intelligence} → {after.Intelligence} · жизнь {before.Life} → {after.Life}");
            panel.Add($"Мана {before.Mana} → {after.Mana} · резерв {before.ReservedMana} → {after.ReservedMana}");
            panel.Add($"Крит {before.CriticalChance} → {after.CriticalChance}%");
            panel.Add($"Защита от магии {before.Defense.Magic} → {after.Defense.Magic}%");
            panel.Add($"Защита от хаоса {before.Defense.Chaos} → {after.Defense.Chaos}%");
            if (target.ActiveSet.Aura == Aura.Challenge &&
                run.Heroes.Any(hero => hero.Alive && hero.ActiveSet.Aura == Aura.Challenge))
                panel.Add("У нескольких героев «Вызов». Перед боем оставьте эту ауру не более чем у одного героя.", Tone.Red);
        }
        panel.Hint($"У героя {request.Seat + 1} останется {owner.Count(request.Item) - 1}. Нужно согласие обоих игроков.");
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
        if (hero.Resurrections > 0) panel.Add($"Воскрешений с Печатью · {hero.Resurrections}", Tone.Red);
        panel.Add($"Искры {hero.Count(Rescue.Spark)} · Печати {hero.Count(Rescue.Seal)}", Tone.Teal);
        panel.Add($"Набор {hero.ActiveSet.Number} · {Auras.Describe(hero.ActiveSet.Aura).Name}", Tone.Teal);
        if (run.Depth >= Prayers.UnlockDepth && run.Alive(seat)) PrayerScreen.Stock(panel, hero);
        if (run.Contracts[seat] is { } contract)
        {
            panel.Add(ContractScreen.Status(contract), Tone.Violet);
            if (action is Decision.Enter route && contract.BreaksOn(route.Route))
                panel.Add("Повторный вход в этот зал сорвёт контракт.", Tone.Red);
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

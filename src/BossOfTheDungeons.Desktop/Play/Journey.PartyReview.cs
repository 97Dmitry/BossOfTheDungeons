using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using static BossOfTheDungeons.Desktop.Play.BattleOrders;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public static Journey PartyReview(PartyCampaign party)
    {
        // This detached view owns no store and has no path to a live party.
        var view = new Journey(CampaignSession.Open(), party.Seed) { _readOnly = true };
        // The first Echo proposal is possible only after the last campaign gate.
        // Even a declined vote cannot send the party back to that gate.
        int boundary = party.History.TakeWhile(d => d is not PartyDecision.Propose { Action: Decision.EnterEcho }).Count();
        var orders = party.History.Select((order, i) =>
        {
            string note = party.ReturnedAt(i) ? " Сработал возврат." : "";
            string label = $"{i + 1} · {party.Heroes[order.Seat].Name}";
            string action = OrderName(order, i > boundary);
            return new Choice($"{label} · {action}", $"{action}.{note} Откройте состояние после решения.",
                Open: () => PartyAt(party, i + 1));
        }).Reverse();
        view.Show(Screen.Review, "Разбор отряда", [.. orders, new("Состав", $"Сид {party.Seed}. Начало похода.",
            Open: () => PartyAt(party, 0)), FieldGuide.Link(() => Discoveries.Empty.Include(party))]);
        return view;
    }

    private static Sheet PartyAt(PartyCampaign source, int count)
    {
        var copy = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
        var rows = new List<Choice>();
        foreach (var order in source.History.Take(count))
        {
            if (copy.History.Count == count - 1 && order is PartyDecision.Act act && copy.Battle is { } before &&
                before.Preview(new PartyCommand(act.Seat, act.Action)) is { } preview)
                rows.Add(new("Прогноз", Changes(before.Members[act.Seat], preview.Next.Members[act.Seat])));
            if (!copy.Play(order.Seat, order)) throw new InvalidDataException("Не удалось воспроизвести решение отряда.");
        }
        var state = copy.Battle is { } battle ? $"Такт {battle.Round} · Ход героя {battle.ActiveSeat + 1}" :
            $"{StateName(copy.State)} · Побед {copy.Cleared}";
        if (copy.Pending is { } pending) state += $" · Ждём {string.Join(", ", pending.Waiting.Select(i => i + 1))}";
        string events = copy.ResolvedCombat && (copy.Battle ?? copy.LastBattle) is { } result
            ? CombatCue.Summary(result.Events, result.Enemies, seat => copy.Heroes[seat].Name) : "";
        rows.Add(new("Итог", $"{state}. Лидер · {copy.Heroes[copy.Leader].Name}.{events}"));
        rows.AddRange(copy.Heroes.Select((hero, seat) =>
        {
            var member = copy.Battle?.Members[seat];
            string life = !copy.Alive(seat) ? "Герой пал." :
                member != null ? $"Жизнь {member.Life} · Барьер {member.Barrier} · Мана {member.Mana}." :
                $"Жизнь {hero.Health} · Золото {hero.Gold} · Осколки {hero.Shards}.";
            return new Choice($"{seat + 1} · {hero.Name}", $"{Archetypes.For(hero.Class).Name} · Ур. {hero.Level}. {life}");
        }));
        return new(Screen.Review, $"Решение {count}", rows);
    }

    private static string OrderName(PartyDecision decision, bool echo) => decision switch
    {
        PartyDecision.Act act => Name(act.Action),
        PartyDecision.Brace brace => $"Щит к щиту · с героем {brace.Partner + 1}",
        PartyDecision.OfferGift gift => $"Подарок герою {gift.To + 1}",
        PartyDecision.Confirm => "Согласие",
        PartyDecision.Decline => "Отказ",
        PartyDecision.PassLead lead => $"Лидерство герою {lead.To + 1}",
        PartyDecision.Revive revive => $"{Rescues.Name(revive.Item)} → {revive.To + 1}",
        PartyDecision.Propose proposal => $"Выбор · {OrderName(proposal.Action, echo)}" +
            (proposal.Payer is int payer ? $" · {Prayers.Name(proposal.Action.ChosenPrayer)} · Герой {payer + 1}" : ""),
        PartyDecision.Personal action => OrderName(action.Action, echo),
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };

    private static string OrderName(Decision order, bool echo) => order switch
    {
        Decision.Enter d => Dungeon.Describe(d.Route, echo ? Dungeon.CampaignDepth + 1 : 1).Name,
        Decision.EnterEcho => "Эхо",
        Decision.OpenAtlas => "Открыть Атлас",
        Decision.Extract => "Вернуться с добычей",
        Decision.Trial trial => $"Испытание · {Atlas.Describe(trial.District).Name}",
        Decision.Venture v => Atlas.Describe(v.District).Name + (v.Peril ? " · Пролом" : " · Дозор"),
        Decision.Sign => "Контракт",
        Decision.Cache cache => cache.Open ? "Осмотреть тайник" : "Пройти мимо тайника",
        Decision.Testimony testimony => GateStory.Label(testimony),
        Decision.Bargain deal => deal.Accept ? "Обмен с путником" : "Отказ от обмена",
        Decision.BuyPrayer p => Prayers.Name(p.Prayer),
        Decision.BuyRescue r => Rescues.Name(r.Item),
        Decision.Learn d => Talents.Describe(d.Talent).Name,
        Decision.Specialize d => Talents.Describe(d.Path).Name,
        Decision.Train d => PathTalents.Describe(d.Choice).Name,
        Decision.Carry d => Keepsakes.Describe(d.Keepsake).Name,
        Decision.SetSkill d => Skill.Get(d.Skill).Name,
        Decision.BuySkill d => $"Книга · {Skill.Get(d.Skill).Name}",
        Decision.Link d => Skill.Describe(d.Support).Name,
        Decision.Unlink d => $"Снять · {Skill.Describe(d.Support).Name}",
        Decision.Attune d => Auras.Describe(d.Aura).Name,
        Decision.SwitchSkills => "Смена набора",
        Decision.Shape d => Facets.Describe(d.Facet).Name,
        Decision.Rest => "Отдых",
        Decision.Trade t => t.Salvage ? "Разбор" : "Продажа",
        Decision.Buy => "Покупка",
        Decision.Equip or Decision.Unequip => "Снаряжение",
        Decision.Infuse d => Infusions.Describe(d.Infusion).Name,
        Decision.Forge or Decision.Inscribe or Decision.Refine or Decision.Temper or Decision.Transfer => "Кузня",
        Decision.Refund or Decision.RefundPath or Decision.RefundAtlas => "Сброс талантов",
        Decision.LearnAtlas => "Таланты Атласа",
        _ => "Подготовка"
    };
}

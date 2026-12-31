using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Presentation.Parties;
using static BossOfTheDungeons.Desktop.Play.BattleOrders;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public static Journey PartyReview(PartyCampaign party)
    {
        // Replay into a separate session so reviewing a turn cannot overwrite the party save.
        var view = new Journey(CampaignSession.Open(), party.Seed) { _readOnly = true };
        // Once the party can vote on the Echo, the campaign gates are behind them.
        int firstEchoProposal = party.History.TakeWhile(d => d is not PartyDecision.Propose { Action: Decision.EnterEcho }).Count();
        var orders = party.History.Select((order, i) =>
        {
            string note = party.ReturnedAt(i) ? " Сработала молитва о возврате." : "";
            string label = $"{i + 1} · {party.Heroes[order.Seat].Name}";
            string action = OrderName(order, i > firstEchoProposal);
            return new Choice($"{label} · {action}", $"{action}.{note} Посмотрите, что изменилось в отряде.",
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
            string resources = !copy.Alive(seat) ? "Герой пал." :
                member != null ? $"Здоровье {member.Life} · Барьер {member.Barrier} · Мана {member.Mana}." :
                $"Здоровье {hero.Health} · Золото {hero.Gold} · Осколки {hero.Shards}.";
            return new Choice($"{seat + 1} · {hero.Name}", $"{Archetypes.For(hero.Class).Name} · Ур. {hero.Level}. {resources}");
        }));
        return new(Screen.Review, $"Решение {count}", rows);
    }

    private static string OrderName(PartyDecision decision, bool echo) => decision switch
    {
        PartyDecision.Act act => Name(act.Action),
        PartyDecision.Brace brace => $"Щит к щиту · с героем {brace.Partner + 1}",
        PartyDecision.OfferGift gift => $"Подарок №{gift.ItemId} → {gift.To + 1}",
        PartyDecision.Confirm vote => $"За предложение №{vote.Proposal}",
        PartyDecision.Decline vote => $"Отказ от предложения №{vote.Proposal}",
        PartyDecision.PassLead lead => $"Передать лидерство герою {lead.To + 1}",
        PartyDecision.Revive revive => $"{Rescues.Name(revive.Item)} → {revive.To + 1}",
        PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int sponsor } =>
            $"Сброс дерева Атласа · герой {sponsor + 1} платит {Atlas.RefundPrice} золота",
        PartyDecision.Propose proposal => $"Предложение · {PartyOrderLabel.Describe(proposal.Action, echo)}" +
            (proposal.Payer is int payer ? $" · {Prayers.Name(proposal.Action.ChosenPrayer)} · Герой {payer + 1}" : ""),
        PartyDecision.Personal action => PartyOrderLabel.Describe(action.Action, echo),
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };
}

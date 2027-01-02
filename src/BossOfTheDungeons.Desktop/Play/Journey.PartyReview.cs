using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Domain.Abilities;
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
        var view = new Journey(party.Seed);
        var cursor = new PartyReviewCursor(party);
        // Once the party can vote on the Echo, the campaign gates are behind them.
        int firstEchoProposal = party.History.TakeWhile(d => d is not PartyDecision.Propose { Action: Decision.EnterEcho }).Count();
        var orders = party.History.Select((order, i) =>
        {
            string note = party.ReturnedAt(i) ? " Сработала молитва о возврате." : "";
            string label = $"{i + 1} · {party.Heroes[order.Seat].Name}";
            string action = OrderName(order, i > firstEchoProposal);
            return new Choice($"{label} · {action}", $"{action}.{note} Посмотрите, что изменилось в отряде.",
                Open: () => PartyResult(cursor, i + 1, $"Решение {i + 1}").Page)
            {
                PartyPoint = PartyPracticePoint.At(party, i)
            };
        }).Reverse();
        view.Show(Screen.Review, "Разбор отряда", [.. orders, new("Состав", $"Сид {party.Seed}. Начало похода.",
            Open: () => PartyResult(cursor, 0, "Состав отряда").Page), FieldGuide.Link(() => Discoveries.Empty.Include(party))]);
        return view;
    }

    private static Choice[] PartyTurns(PartyCampaign source, IReadOnlyList<int> positions)
    {
        var cursor = new PartyReviewCursor(source);
        var turns = new List<Choice>();
        foreach (int position in positions)
        {
            var order = cursor.OrderAt(position);
            bool entrance = turns.Count == 0;
            string title = entrance ? "До первого хода" : $"Ход {turns.Count}";
            var (page, detail) = PartyResult(cursor, position + 1, title);
            var actor = source.Heroes[order.Seat];
            string label = entrance ? title : $"{actor.Name} · {OrderName(order, source.EnteredEcho)}";
            turns.Add(new(label, detail, Open: () => page, ReplayHero: actor)
            {
                PartyPoint = PartyPracticePoint.At(source, position)
            });
        }
        return [.. turns];
    }

    private static (Sheet Page, string Summary) PartyResult(PartyReviewCursor cursor, int count, string title)
    {
        var rows = new List<Choice>();
        var previous = cursor.Through(Math.Max(0, count - 1));
        var levels = previous.Heroes.Select(hero => hero.Level).ToArray();
        if (count > 0 && previous.Battle is { } before)
        {
            string? forecast = cursor.OrderAt(count - 1) switch
            {
                PartyDecision.Act act when before.Preview(new PartyCommand(act.Seat, act.Action)) is { } preview =>
                    PartyForecastText(before, preview.Next, act),
                PartyDecision.Brace brace when previous.Preview(brace) is { } plan =>
                    $"Каждый потратит {plan.Cost} маны. Барьер · {previous.Heroes[brace.Seat].Name} +{plan.ActorBarrier}, " +
                    $"{previous.Heroes[brace.Partner].Name} +{plan.PartnerBarrier}.",
                PartyDecision.Revive revive when previous.Preview(revive) is { } raised =>
                    $"{previous.Heroes[revive.To].Name} вернётся в бой с {raised.Life} ед. здоровья.",
                _ => null
            };
            if (forecast != null) rows.Add(new("Прогноз", forecast));
        }
        var copy = cursor.Through(count);
        var state = copy.Battle is { } battle ? $"Такт {battle.Round} · Ход героя {battle.ActiveSeat + 1}" :
            copy.ResolvedCombat && copy.LastReturned ? "Сработала молитва о возврате" :
            copy.ResolvedCombat && copy.LastBattle is { } last ? last.Won ? "Победа отряда" : "Поражение отряда" :
            $"{StateName(copy.State)} · Побед {copy.Cleared}";
        if (copy.Pending is { } pending) state += $" · Ждём {string.Join(", ", pending.Waiting.Select(i => i + 1))}";
        // The camp may have already healed or revived the heroes after the final turn.
        var fight = copy.Battle ?? (copy.ResolvedCombat ? copy.LastBattle : null);
        string summary = $"{state}. Лидер · {copy.Heroes[copy.Leader].Name}.";
        if (copy.ResolvedCombat && fight != null)
        {
            summary += CombatCue.Summary(fight.Events, fight.Enemies, seat => copy.Heroes[seat].Name);
            summary += EnemyHealth(fight.Room);
            if (cursor.OrderAt(count - 1) is PartyDecision.Propose { Action: Decision.Encounter })
                summary += OpeningMoves(fight.Room, fight.Events.Select(entry => entry.Event));
        }
        rows.Add(new("Итог", summary));
        rows.AddRange(copy.Heroes.Select((hero, seat) =>
        {
            var member = fight?.Members[seat];
            bool alive = member != null ? member.Life > 0 : copy.Alive(seat);
            string resources = !alive ? "Герой пал." :
                member != null ? $"Здоровье {member.Life} · Барьер {member.Barrier} · Мана {member.Mana}." :
                $"Здоровье {hero.Health} · Золото {hero.Gold} · Осколки {hero.Shards}.";
            int level = member == null ? hero.Level : levels[seat];
            string name = RecordedHeroLabel(seat, hero);
            return new Choice(name, $"{Archetypes.For(hero.Class).Name} · Ур. {level}. {resources}");
        }));
        return (new(Screen.Review, title, rows), summary);
    }

    private static string RecordedHeroLabel(int seat, Character hero) =>
        hero.Name == $"Герой {seat + 1}" ? hero.Name : $"{seat + 1} · {hero.Name}";

    private static string PartyForecastText(PartyBattle before, PartyBattle after, PartyDecision.Act act)
    {
        string changes = Changes(before.Members[act.Seat], after.Members[act.Seat]);
        if (act.Action.Kind == ActionKind.Guard)
        {
            string hint = GuardHint(before.Heroes[act.Seat], before.StatsFor(act.Seat), before.Enemies,
                after.Events.Select(e => e.Event), party: true);
            return $"{changes}. {hint}.";
        }
        int target = act.Action.Target;
        if (act.Action.Skill is SkillId.Cover or SkillId.Bandage)
        {
            var ally = before.Members[target];
            var result = after.Members[target];
            string aid = act.Action.Skill == SkillId.Cover
                ? $"Барьер {ally.Barrier} → {result.Barrier}"
                : $"Здоровье {ally.Life} → {result.Life}";
            return $"{before.Heroes[act.Seat].Name} · {changes}. {before.Heroes[target].Name} · {aid}.";
        }
        string path = PathChanges(after.Events.Select(e => e.Event));
        if (path.Length > 0) changes += $" · {path}";
        if (!act.Action.TargetsEnemy()) return changes;
        string targets = Targets(after.Events.Select(e => e.Event), i => before.Enemies[i].Name);
        return $"{(targets.Length > 0 ? targets : before.Enemies[target].Name)} · {changes}.";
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

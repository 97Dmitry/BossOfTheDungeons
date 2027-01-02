namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard : IPartyBoard
{
    private const int BagWindow = 12;
    private const int LastEvents = 16;

    public int LastBagPage(Character hero) => LastPage(hero);
    private static int LastPage(Character hero) => Math.Max(0, (hero.Inventory.Bag.Count - 1) / BagWindow);

    public string[] Describe(PartyCampaign run, int seat, int bagPage = 0, string? section = null)
    {
        if ((uint)seat >= run.Heroes.Count) return [];
        var hero = run.Heroes[seat];
        var lines = new Panel
        {
            $"Вы · {Labels.PartyHero(seat, hero, compact: true)} · лидер {run.Leader + 1}",
            run.CurrentHall is { } hall ? $"Мастерская · {hall.Name} · {Dungeon.Region(run.DisplayDepth)}"
                : run.Atlas is { } city ? $"Атлас · круг {city.Rank} · печати {city.Seals.Count}/3 · короны {city.Crowns}"
                : Labels.Floor(run.DisplayDepth)
        };
        if (run.CurrentHall != null) DescribeWorkshop(lines, run, seat);
        if (section != null && RoomStory.IsSection(section) && RoomStory.CanRead(run) &&
            RoomStory.Select(run.Story, section) is { } page)
        {
            DescribeNames(lines, run, seat, [page]);
            return Text(lines);
        }
        if (section != null && CanBrowse(run, seat))
        {
            lines.Add(Labels.Wallet(hero));
            if (hero.Inventory.Bag.Count > BagWindow)
                lines.Add($"Сумка · часть {bagPage + 1}/{LastBagPage(hero) + 1} · всего вещей {hero.Inventory.Bag.Count}");
            DescribeSection(lines, run, seat, section);
            return Text(lines);
        }
        if (run.Pending is { } proposal)
        {
            lines.Add($"Предлагает герой {proposal.Decision.Seat + 1}");
            lines.AddRange(Terms(run, seat, proposal.Decision));
            lines.Add($"Ждём ответа · {string.Join(", ", proposal.Waiting.Select(i => i + 1))}");
        }
        else if (run.State == CampaignState.Camp && run.Atlas == null)
            PartyCampView.Map(lines, run);
        else if (run.CurrentHall == null && run.State is CampaignState.Fallen or CampaignState.Crowned or CampaignState.Completed)
            DescribeNames(lines, run, seat, run.Story);
        else if (run.State == CampaignState.Crossroads && run.CurrentHall == null)
            Crossroads(lines, run, seat);
        for (int i = 0; i < run.Heroes.Count; i++)
        {
            var ally = run.Heroes[i];
            var member = run.Battle?.Members[i];
            string life = !run.Alive(i) ? "пал" : member == null ? $"Ж {ally.Health}/{ally.Stats().Life}"
                : $"Ж {member.Life}/{run.Battle!.StatsFor(i).Life} Б {member.Barrier} М {member.Mana}";
            var identity = Labels.Identity(ally);
            if (!NamedBySeat(i, ally)) identity = $"{i + 1} {identity}";
            lines.Add($"{identity} · {life}");
            if (member is { Life: > 0 })
            {
                lines.Add(TacticalInfo.Readiness(member.HeroInitiative, member.HeroReadiness));
                if (member.Wounds.Active.Count > 0) lines.Add(Labels.Effects(member.Wounds, member.Time));
                if (member.Guarded) lines.Add("Под защитой");
            }
        }

        if (run.Battle is { } fight) Field(lines, fight, seat);
        else
        {
            if (run.LastBattle is { } last)
            {
                lines.Add(run.LastReturned ? "Молитва вернула отряд к выбору боя." :
                    last.Won ? "Победа отряда" : "Все герои пали. Поход завершён.");
                Events(lines, last);
            }
            if (run.Alive(seat) && !PartyBattle.CanBegin(run.Heroes))
                lines.Add("Перед боем оставьте «Вызов» не более чем у одного живого героя.");
            if (run.State == CampaignState.Camp)
            {
                var stats = hero.Stats();
                lines.Add($"Золото {hero.Gold} · осколки {hero.Shards} · фляга {hero.Flasks}");
                lines.Add($"Сила {stats.Strength} · ловкость {stats.Dexterity} · интеллект {stats.Intelligence}");
                lines.Add($"Мана {stats.Mana} · мощь {stats.Power} · броня {stats.Defense.Armor}");
                lines.Add($"Набор {hero.ActiveSet.Number} · {Auras.Describe(stats.Aura).Name}");
                lines.Add(string.Join(" · ", hero.Skills.Select(id => Skill.Get(id).Name)));
                if (hero.Inventory.Bag.Count > BagWindow)
                    lines.Add($"Сумка · часть {bagPage + 1}/{LastBagPage(hero) + 1} · всего вещей {hero.Inventory.Bag.Count}");
            }
            if (run.Atlas is { } atlas)
            {
                lines.Add($"Тревога {atlas.Alarm}/{Atlas.MaxAlarm} · очки дерева {atlas.Points}");
                if (atlas.Active != null) Loot(lines, "Под риском", run.Cargo[seat]);
                else
                {
                    if (atlas.Seals.Count > 0) lines.Add("Печати · " + string.Join(", ", atlas.Seals.Order().Select(id => Atlas.Describe(id).Name)));
                    if (atlas.Talents.Count > 0) lines.Add(string.Join(" · ", atlas.Talents.Order().Select(AtlasScreen.TalentName)));
                    if (run.LastReturns[seat] is { } trip)
                        Loot(lines, trip.Kind == ReturnKind.Lost ? "Потеряно" : "Вывезено", trip.Cargo);
                }
            }
            else if (run.CurrentHall == null && run.LastRewards[seat] is { } reward)
                Loot(lines, "Последняя награда", reward);
            if (run.CurrentHall == null && run.Depth >= Prayers.UnlockDepth) PrayerScreen.Stock(lines, hero);
        }
        if (hero.Count(Rescue.Spark) + hero.Count(Rescue.Seal) > 0)
            lines.Add($"Искры {hero.Count(Rescue.Spark)} · Печати {hero.Count(Rescue.Seal)}");
        if (run.Contracts[seat] is { } contract)
        {
            lines.Add($"Контракт · {ContractScreen.Status(contract)}");
            if (contract.Active) lines.Add(ContractScreen.Rule(contract.Kind));
        }
        return Text(lines);
    }

    private static string[] Text(Panel lines) => [.. lines.Select(line => line.Text)];

    private static bool NamedBySeat(int seat, Character hero) => hero.Name == $"Герой {seat + 1}";

    private static string Mention(int seat, Character hero) =>
        NamedBySeat(seat, hero) ? hero.Name : $"герой {seat + 1} {hero.Name}";

    private static Panel Terms(PartyCampaign run, int seat, PartyDecision decision)
    {
        if (decision is PartyDecision.Passage passage)
            return WorkshopTerms(run, run.CurrentHall!.Exits.Single(e => e.Id == passage.ExitId));
        // Only the recipient may see a comparison against their gear.
        if (decision is PartyDecision.OfferGift gift)
        {
            var lines = new Panel { $"Подарок · герой {gift.Seat + 1} → герой {gift.To + 1}" };
            var item = run.Gift(gift.Seat, gift.ItemId)!;
            PartyCampView.GiftPower(lines, run, seat, gift, item);
            if (seat == gift.To) Fit(lines, run.Heroes[seat], item);
            else lines.AddRange(GearInfo.Describe(item));
            lines.Add("Подарить эту вещь ещё раз не получится.");
            return lines;
        }
        if (decision is PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int payer })
        {
            var lines = new Panel
            {
                $"Сбросить таланты Атласа у всего отряда. Очков к возврату · {run.Atlas!.Talents.Count}",
                $"Герой {payer + 1} платит {Atlas.RefundPrice} золота"
            };
            if (seat == payer) lines.Add($"Останется · {run.Heroes[seat].Gold - Atlas.RefundPrice} золота");
            return lines;
        }
        var room = decision is not PartyDecision.Propose offer ? null : offer.Action switch
        {
            Decision.Enter floor => run.Scout(floor.Route),
            Decision.Venture or Decision.Trial => run.Scout(run.Alive(seat) ? seat : run.Leader, offer.Action),
            _ => null
        };
        var panel = PartyCampView.Summary(run, seat, decision, room);
        if (decision is PartyDecision.Propose proposal)
            AddTerms(panel, run, seat, proposal.Action, room);
        return panel;
    }

    private static void Events(Panel lines, PartyBattle fight)
    {
        var events = new Panel();
        PartyBattleView.Events(events, fight, fight.Events);
        if (events.Count > LastEvents) lines.AddRange(HitReport.Party(fight, fight.Events).Take(events.Count - LastEvents));
        lines.AddRange(events.TakeLast(LastEvents));
    }

    private static void Field(Panel lines, PartyBattle fight, int seat)
    {
        var member = fight.Members[seat];
        lines.Add($"Такт {fight.Round}/{Battle.RoundLimit} · время {TacticalInfo.Time(fight.Time)}");
        if (member.NextWave is int wave) lines.Add($"Следующая волна · такт {wave}");
        PrayerScreen.Status(lines, fight.Prayer, fight.PrayerTriggered, fight.Over, fight.PrayerPayer);
        for (int i = 0; i < fight.Enemies.Count; i++)
        {
            var enemy = fight.Enemies[i];
            if (!enemy.Alive) continue;
            lines.Add($"Враг {i + 1} {enemy.Name} · Ж {enemy.Health}/{enemy.MaxHealth} · сила {enemy.Strength}");
            lines.Add(TacticalInfo.Readiness(enemy.Initiative, enemy.Readiness) +
                $" · энергия {enemy.Energy}" + (enemy.Blocking ? " · блок" : ""));
            if (enemy.Effects.Active.Count > 0) lines.Add(Labels.Effects(enemy.Effects, fight.Time));
            if (fight.ProvokerOf(i) is int target) lines.Add($"Провокатор · герой {target + 1}");
        }
        Events(lines, fight);
        if (member.Life > 0)
        {
            var rhythm = Rhythm.For(fight.Heroes[seat].Class);
            lines.Add($"Фляга {member.Flasks} · {rhythm.Resource} {member.Charge}/{rhythm.Limit}");
            if (member.Provoker is int foe) lines.Add($"Провокатор · враг {foe + 1}");
        }
        if (fight.ActiveSeat is int actor)
            lines.Add($"Ход · {Mention(actor, fight.Heroes[actor])}");
    }

    public IReadOnlyList<BoardChoice> Choices(PartyCampaign run, int seat, int bagPage = 0, string? section = null)
    {
        if (run.Pending != null || !run.Alive(seat) || run.DecisionsLeft == 0) return [];
        if (section != null)
            return CanBrowse(run, seat) ? [.. SectionChoices(run, seat, bagPage, section)] : [];
        if (run.Battle is { } battle)
        {
            if (battle.ActiveSeat != seat) return [];
            var moves = Moves(battle, seat).ToList();
            moves.InsertRange(Math.Min(1, moves.Count), Braces(run, seat));
            moves.AddRange(Revivals(run, seat, Rescue.Spark));
            return moves;
        }
        if (run.CurrentHall is { } hall)
            return run.State == CampaignState.Crossroads && seat == run.Leader
                ? [.. hall.Exits.Where(e => run.WorkshopProgress.Blocked(e.Talent) == null)
                    .Select(e => new BoardChoice($"exit:{e.Id}", $"[{e.Symbol}] {e.Name}",
                    new PartyDecision.Passage(seat, hall.Id, e.Id)))] : [];
        var choices = new List<BoardChoice>();
        if (seat == run.Leader) choices.AddRange(Routes(run, seat));
        if (run.State is CampaignState.Camp or CampaignState.Crossroads)
        {
            choices.AddRange(Revivals(run, seat, Rescue.Seal));
            choices.AddRange(Preparation(run, seat, bagPage));
        }
        if (seat == run.Leader)
            foreach (int i in Enumerable.Range(0, run.Heroes.Count).Where(i => i != seat && run.Alive(i)))
                choices.Add(new($"lead:{i}", $"Передать лидерство · {i + 1} {run.Heroes[i].Name}", new PartyDecision.PassLead(seat, i)));
        return choices;
    }

    private static IEnumerable<BoardChoice> Braces(PartyCampaign run, int seat)
    {
        for (int i = 0; i < run.Heroes.Count; i++)
        {
            var request = new PartyDecision.Brace(seat, i);
            if (run.Preview(request) is { } plan)
                yield return new($"brace:{i}", $"Щит к щиту · {run.Heroes[i].Name} · по {plan.Cost} м.", request);
        }
    }

    private static IEnumerable<BoardChoice> Revivals(PartyCampaign run, int seat, Rescue item)
    {
        for (int i = 0; i < run.Heroes.Count; i++)
        {
            var request = new PartyDecision.Revive(seat, i, item);
            if (run.Preview(request) is { } effect)
                yield return new($"revive:{i}", $"{Rescues.Name(item)} · {Labels.PartyHero(i, run.Heroes[i], compact: true)} · +{effect.Life} Ж", request);
        }
    }

    private static IEnumerable<BoardChoice> Moves(PartyBattle fight, int seat)
    {
        var hero = fight.Heroes[seat];
        foreach (var id in hero.Skills.Prepend(SkillId.Basic))
        {
            bool ally = id is SkillId.Bandage or SkillId.Cover;
            int count = ally ? fight.Heroes.Count : fight.Enemies.Count;
            var plan = Skill.IsPartyOnly(id) ? null : SkillPlan.Build(hero, fight.StatsFor(seat), id);
            string skill = id.ToString().ToLowerInvariant();
            for (int i = 0; i < count; i++)
            {
                foreach (var action in new[] { Command.Attack(id, i), Command.Interrupt(id, i), Command.Empower(id, i) })
                {
                    if (fight.Blocked(new(seat, action)) != null) continue;
                    string kind = action.Kind switch
                    {
                        ActionKind.Interrupt => "interrupt",
                        ActionKind.Empower => "empower",
                        _ => "hit"
                    };
                    string target = ally ? Mention(i, fight.Heroes[i]) : $"враг {i + 1} {fight.Enemies[i].Name}";
                    int cost = plan == null ? Skill.Get(id).Cost : action.ManaCost(plan);
                    string price = cost == 0 ? "" : $" · {cost} м.";
                    if (plan is { LifeCost: > 0 }) price += $" · {plan.LifeCost} Ж";
                    yield return new($"{kind}:{skill}:{i}", $"{Labels.ActionName(action)} → {target}{price}", new PartyDecision.Act(seat, action));
                }
            }
        }
        if (fight.Blocked(new(seat, Command.Guard)) == null)
            yield return new("guard", "Защита", new PartyDecision.Act(seat, Command.Guard));
        if (fight.Blocked(new(seat, Command.Flask)) == null)
            yield return new("flask", "Фляга · ход не тратится", new PartyDecision.Act(seat, Command.Flask));
    }

    public string[]? Preview(PartyCampaign run, int seat, BoardChoice choice, int bagPage = 0, string? section = null)
    {
        if (choice.ToDecision().Seat != seat || !Choices(run, seat, bagPage, section).Contains(choice)) return null;
        if (choice.ToDecision() is PartyDecision.Act move)
        {
            var fight = run.Battle!;
            var order = new PartyCommand(seat, move.Action);
            var outcome = fight.Preview(order);
            if (outcome == null) return null;
            var details = PartyBattleView.Preview(fight, order, outcome);
            if (move.Action.Kind == ActionKind.Flask && run.Contracts[seat] is { Kind: ContractKind.Abstinence, Active: true })
                details.Add("Фляга сорвёт контракт для всего отряда.");
            return Text(details);
        }
        if (choice.ToDecision() is PartyDecision.Personal personal)
            return PersonalPreview(run, seat, personal.Action, choice.Label);
        return Text(Terms(run, seat, choice.ToDecision()));
    }
}

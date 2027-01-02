namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static bool CanBrowse(PartyCampaign run, int seat) =>
        run.State == CampaignState.Camp && run.Pending == null && run.Alive(seat) && run.DecisionsLeft > 0;

    // These are view switches, not decisions. In particular a map key identifies
    // a route on the host. A client cannot supply its own hazards or stakes.
    public IReadOnlyList<MenuChoice> Sections(PartyCampaign run, int seat, int bagPage = 0, string? section = null)
    {
        if ((uint)seat >= run.Heroes.Count) return [];
        if (section != null)
            return RoomStory.IsSection(section) && RoomStory.CanRead(run) ? [.. StoryLinks(run.Story, section)] : [];
        // A fallen member can still read the story, but does not vote.
        if (!CanBrowse(run, seat)) return RoomStory.CanRead(run) ? [NamesMenu] : [];
        var hero = run.Heroes[seat];
        var sections = new List<MenuChoice>
        {
            new("section-hero", "Герой · развитие и отдых"),
            new("section-skills", "Умения · наборы и связи"),
            new("section-bag", "Сумка · снаряжение и подарки"),
            new("section-shop", "Лавка · товары и цены")
        };
        if (RoomStory.CanRead(run)) sections.Add(NamesMenu);
        if (seat == run.Leader && run.OffersContracts)
            sections.Add(new("section-contracts", "Контракты Эха · выбрать награду"));
        foreach (var map in Maps(run, seat))
            sections.Add(new($"section-{MapKey(map)}", $"Карта · {Labels.AtlasRoute(map)}"));
        foreach (int i in BagIndices(hero, bagPage))
            if (!hero.Inventory.Bag[i].Sealed)
                sections.Add(new($"section-forge.{i}", $"Кузня · {i + 1} {hero.Inventory.Bag[i].Name}"));
        return sections;
    }

    private static IEnumerable<BoardChoice> SectionChoices(PartyCampaign run, int seat, int page, string section)
    {
        if (section == RoomStory.Section)
        {
            if (seat != run.Leader) yield break;
            foreach (var option in run.Story[^1].Options)
            {
                var order = option.Order;
                if (run.CanProposeTestimony(order))
                    yield return new(RoomStory.AnswerKey(order), option.Label, new PartyDecision.Propose(seat, order));
            }
        }
        else if (RoomStory.IsSection(section)) yield break;
        else if (section is "shop" or "hero" or "bag" or "skills")
        {
            foreach (var choice in Preparation(run, seat, page))
            {
                var group = (choice.ToDecision() as PartyDecision.Personal)?.Action switch
                {
                    Decision.Buy or Decision.BuySkill or Decision.BuyPrayer or Decision.BuyRescue => "shop",
                    Decision.SwitchSkills or Decision.SetSkill or Decision.Shape or Decision.Attune or
                        Decision.Link or Decision.Unlink => "skills",
                    null or Decision.Trade or Decision.Forge or Decision.Equip or Decision.Unequip => "bag",
                    _ => "hero"
                };
                if (group == section) yield return choice;
            }
        }
        else if (section == "contracts" && seat == run.Leader && run.OffersContracts)
        {
            if (run.Heroes.Any(h => h.Alive && h.Shards < EchoContract.Price)) yield break;
            foreach (var kind in Enum.GetValues<ContractKind>())
                foreach (var order in EchoContract.Options(kind))
                {
                    string slot = Labels.SlotName(order.Slot);
                    if (order.Weapon != null) slot += $" · {run.Offer(seat, order)!.Reward.BaseName}";
                    yield return new($"sign:{kind}:{order.Slot}:{order.Weapon}", $"{ContractScreen.Name(kind)} · {slot}",
                        new PartyDecision.Propose(seat, order));
                }
        }
        else if (ForgeTarget(run.Heroes[seat], section) is int target)
        {
            foreach (var choice in Workshop(run, seat, target, page)) yield return choice;
        }
        else
        {
            foreach (var map in Maps(run, seat).Where(route => MapKey(route) == section))
                foreach (var choice in Encounters(run, seat, map))
                    yield return choice;
        }
    }

    private static void DescribeSection(Panel lines, PartyCampaign run, int seat, string section)
    {
        var hero = run.Heroes[seat];
        if (section == "hero")
        {
            lines.Add($"Опыт {hero.Experience}/{hero.NextLevel} · очки талантов {hero.Points} · подкласса {hero.PathPoints}");
            if (hero.Learned.Count == 0)
                lines.Add($"Старт для вашего класса · {Talents.Start(hero.Class).Name}. Можно начать с любой группы.");
            lines.Add($"Фляга · {Infusions.Describe(hero.Infusion).Name}");
            lines.Add(Labels.Flask(hero, hero.Infusion));
            if (run.Atlas != null) lines.Add($"Оберег · {Keepsakes.Describe(hero.Keepsake).Name}");
            if (run.Cleared < Dungeon.BossInterval)
                lines.Add($"Подкласс и первая настойка откроются после этажа {Dungeon.BossInterval}.");
            foreach (var talent in hero.Learned.Order()) lines.Add($"Талант · {Talents.Describe(talent).Name}");
            foreach (var node in hero.Disciplines.Order()) lines.Add($"Талант подкласса · {PathTalents.Describe(node).Name}");
            if (hero.Learned.Count > 0) lines.Add($"Сброс талантов · {hero.RefundCost} з.");
            if (hero.Disciplines.Count > 0) lines.Add($"Сброс талантов подкласса · {PathTalents.RefundPrice} з.");
            if (run.Contracts[seat] is { } contract)
                lines.AddRange(GearInfo.Compare(hero, contract.Reward, contract.Order.Slot));
        }
        else if (section == "skills")
        {
            SetInfo(lines, hero, hero.ActiveSet);
            if (hero.ReserveSet is { } reserve) SetInfo(lines, hero, reserve);
            else if (!hero.CanSwitchSkills) lines.Add($"Второй набор с ур. {SkillSet.UnlockLevel}.");
            if (hero.Level < Auras.UnlockLevel) lines.Add($"Ауры с ур. {Auras.UnlockLevel}.");
            if (hero.Level < Facets.UnlockLevel) lines.Add($"Грани с ур. {Facets.UnlockLevel}.");
            lines.Add($"Ячеек умений {hero.SkillSlots} · связей на умение {hero.LinkSlots}");
            foreach (var id in hero.Skills) SkillInfo.Append(lines, hero, SkillPlan.Build(hero, hero.Stats(), id));
        }
        else if (section == "bag")
        {
            lines.Add("Добычу можно подарить один раз. Вещь нельзя подарить, если её уже надевали или меняли в кузне.");
            foreach (var (slot, item) in hero.Inventory.Equipped.OrderBy(e => e.Key))
            {
                lines.Add(Labels.SlotName(slot));
                lines.AddRange(GearInfo.Describe(item));
            }
        }
        else if (section == "shop")
        {
            var shop = run.Shops[seat];
            lines.Add("Лавка · примерка не меняет снаряжение.");
            foreach (var item in shop.Products)
            {
                lines.Add($"{item.Name} · цена {item.Price} з.");
                if (item.Price <= hero.Gold) continue;
                lines.Add($"Не хватает {item.Price - hero.Gold} з.");
                Fit(lines, hero, item);
            }
            lines.Add($"Цена одного умения · {Shop.SkillPrice} з.");
            if (hero.Gold < Shop.SkillPrice)
                foreach (var id in Skill.OrdinaryFor(hero).Where(id => !hero.Knows(id)))
                    lines.Add($"{Skill.Get(id).Name} · {Skill.Get(id).Description}");
            if (run.Depth < Prayers.UnlockDepth) lines.Add($"Молитвы с этажа {Prayers.UnlockDepth}.");
            else
                foreach (var offer in PrayerScreen.Offers(hero, shop).Where(o => o.Row.Blocked != null))
                    lines.Add($"{offer.Row.Label} · {offer.Row.Value} · {offer.Row.Blocked}");
        }
        else if (section == "contracts" && seat == run.Leader && run.OffersContracts)
        {
            lines.Add($"Боев по контракту · {EchoContract.Rooms}. Взнос каждого живого героя · {EchoContract.Price} оск.");
            foreach (var kind in Enum.GetValues<ContractKind>())
                lines.Add($"{ContractScreen.Name(kind)} · {ContractScreen.Rule(kind)}");
            if (run.Heroes.Any(h => h.Alive && h.Shards < EchoContract.Price))
                lines.Add("Не всем хватает осколков. Разберите ненужные вещи в сумке.");
        }
        else if (ForgeTarget(hero, section) is int target)
            ForgeInfo(lines, run, hero, target);
        else
            foreach (var map in Maps(run, seat).Where(route => MapKey(route) == section))
            {
                lines.Add($"Карта · {Labels.AtlasRoute(map)}");
                MapInfo(lines, run.Atlas!, map);
            }
    }
}

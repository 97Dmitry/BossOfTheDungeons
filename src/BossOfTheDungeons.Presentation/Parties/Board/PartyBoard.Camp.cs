namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    private static IEnumerable<BoardChoice> Routes(PartyCampaign run, int seat)
    {
        if (run.State == CampaignState.Crowned)
            yield return new("echo", "Войти в Эхо", new PartyDecision.Propose(seat, new Decision.EnterEcho()));
        if (run.State == CampaignState.Completed)
            yield return new("atlas", "Открыть Атлас", new PartyDecision.Propose(seat, new Decision.OpenAtlas()));
        if (run.State is not (CampaignState.Camp or CampaignState.Crossroads)) yield break;
        if (run.State == CampaignState.Crossroads)
            yield return new("extract", "Забрать добычу", new PartyDecision.Propose(seat, new Decision.Extract()));

        if (run.Atlas is { } city)
            foreach (var talent in Enum.GetValues<AtlasTalent>().Where(city.CanLearn))
                yield return new($"atlas:{talent}", $"Изучить · {AtlasScreen.TalentName(talent)}",
                    new PartyDecision.Propose(seat, new Decision.LearnAtlas(talent)));

        if (run.Atlas is { Talents.Count: > 0, Active: null })
            for (int i = 0; i < run.Heroes.Count; i++)
                if (run.Alive(i) && run.Heroes[i].Gold >= Atlas.RefundPrice)
                    yield return new($"atlas:reset:{i}", $"Сброс талантов Атласа · герой {i + 1} · {Atlas.RefundPrice} з.",
                        new PartyDecision.Propose(seat, new Decision.RefundAtlas(), i));

        if (PartyBattle.CanBegin(run.Heroes))
            foreach (var choice in Encounters(run, seat)) yield return choice;

        if (run.Cache is { } cache && run.CanProposeCache(false))
        {
            if (run.CanProposeCache(true))
                yield return new("cache:open", $"Осмотреть тайник · {cache.Price} з. → {cache.Shards} оск. каждому",
                    new PartyDecision.Propose(seat, new Decision.Cache(true)));
            yield return new("cache:pass", "Пройти мимо тайника", new PartyDecision.Propose(seat, new Decision.Cache(false)));
        }
        if (run.Trade is { } trade && run.CanProposeTrade(false))
        {
            if (run.CanProposeTrade(true))
                yield return new("bargain:accept", $"Обмен · {trade.Terms} каждому",
                    new PartyDecision.Propose(seat, new Decision.Bargain(true)));
            yield return new("bargain:pass", "Отказаться от обмена", new PartyDecision.Propose(seat, new Decision.Bargain(false)));
        }
    }

    private static IEnumerable<BoardChoice> Encounters(PartyCampaign run, int seat, AtlasRoute? map = null)
    {
        foreach (var (id, label, order) in Entrances(run, map))
        {
            yield return new(id, label, new PartyDecision.Propose(seat, order));
            for (int i = 0; i < run.Heroes.Count; i++)
            {
                if (!run.Alive(i)) continue;
                foreach (var prayer in Prayers.All.Where(p => run.Heroes[i].Count(p) > 0))
                    yield return new($"{id}:{prayer}:{i}", $"{label} · {Prayers.Name(prayer)} · герой {i + 1}",
                        new PartyDecision.Propose(seat, order.WithPrayer(prayer), i));
            }
        }
    }

    private static IEnumerable<(string Id, string Label, Decision.Encounter Action)> Entrances(PartyCampaign run, AtlasRoute? map)
    {
        if (run.Atlas is not { } city)
        {
            foreach (var route in run.Routes)
                yield return ($"enter:{route.ToString().ToLowerInvariant()}", Dungeon.Describe(route, run.Depth).Name,
                    new Decision.Enter(route));
            yield break;
        }

        foreach (var district in Enum.GetValues<District>())
        {
            string name = Atlas.Describe(district).Name;
            if (map == null && city.CanChallenge(district))
                yield return ($"trial:{district}", $"Испытание · {name}", new Decision.Trial(district));
            if (city.InTrial || city.Active is { } current && current != district ||
                district == District.Heart && (!city.HeartOpen || map != null)) continue;
            string prefix = map is { } route ? $"{MapKey(route)}:" : "";
            yield return ($"{prefix}patrol:{district}", $"{name} · Дозор", new Decision.Venture(district, false, map));
            yield return ($"{prefix}breach:{district}", $"{name} · Пролом", new Decision.Venture(district, true, map));
        }
    }

    private static IEnumerable<(Talent Id, string Kind)> TalentOptions(Character hero)
    {
        var start = hero.Learned.Count == 0 ? Talents.Start(hero.Class) : null;
        var ordinary = new List<Talent>();
        foreach (var branch in Talents.Branches)
            foreach (var talent in branch.Nodes)
            {
                if (!Talents.CanReach(talent, hero.Learned)) continue;
                if (talent == start?.Root) yield return (talent, "Старт");
                else if (talent == branch.Junction && !hero.Has(branch.Root)) yield return (talent, "Переход");
                else ordinary.Add(talent);
            }
        foreach (var talent in ordinary) yield return (talent, "Талант");
    }

    private static IEnumerable<BoardChoice> Preparation(PartyCampaign run, int seat, int bagPage)
    {
        var hero = run.Heroes[seat];
        BoardChoice Personal(string id, string label, Decision action) => new(id, label, new PartyDecision.Personal(seat, action));
        if (hero.CanSwitchSkills) yield return Personal("switch", "Сменить набор умений", new Decision.SwitchSkills());
        if (run.State == CampaignState.Crossroads)
        {
            if (hero.ActiveSet.Aura == Aura.Challenge && !PartyBattle.CanBegin(run.Heroes))
                yield return Personal("dispel", "Снять ауру «Вызов»", new Decision.Attune(Aura.None));
            yield break;
        }

        if (hero.Gold >= run.RestPrice && hero.Health < hero.Stats().Life)
            yield return Personal("rest", $"Отдых · {run.RestPrice} з.", new Decision.Rest());
        foreach (var infusion in Enum.GetValues<Infusion>().Where(i => hero.Infusion != i && run.Cleared >= Infusions.Unlock(i)))
            yield return Personal($"infuse:{infusion}", $"Фляга · {Infusions.Describe(infusion).Name}", new Decision.Infuse(infusion));
        if (hero.Learned.Count > 0 && hero.Gold >= hero.RefundCost)
            yield return Personal("reset:talents", $"Сброс талантов · {hero.RefundCost} з.", new Decision.Refund());
        if (hero.Disciplines.Count > 0 && hero.Gold >= PathTalents.RefundPrice)
            yield return Personal("reset:path", $"Сброс талантов подкласса · {PathTalents.RefundPrice} з.", new Decision.RefundPath());

        var shop = run.Shops[seat];
        if (run.Depth >= Prayers.UnlockDepth)
        {
            foreach (var offer in PrayerScreen.Offers(hero, shop).Where(o => o.Row.Blocked == null))
            {
                string id = offer.Purchase is Decision.BuyPrayer p ? $"prayer:{p.Prayer}" : $"rescue:{shop.RescueOffer}";
                yield return Personal(id, $"Купить · {offer.Row.Label} · {offer.Row.Value}", offer.Purchase);
            }
        }

        foreach (var choice in Bag(run, seat, bagPage)) yield return choice;
        if (hero.Points > 0)
            foreach (var (talent, kind) in TalentOptions(hero))
                yield return Personal($"learn:{talent}", $"{kind} · {Talents.Describe(talent).Name}", new Decision.Learn(talent));
        if (hero.Path == Ascendancy.None && run.Cleared >= Dungeon.BossInterval)
            foreach (var path in Talents.Paths(hero.Class))
                yield return Personal($"path:{path}", $"Выбрать подкласс · {Talents.Describe(path).Name} · до конца похода", new Decision.Specialize(path));
        foreach (var node in PathTalents.For(hero.Path).Where(d => PathTalents.Blocked(hero, d) == null))
            yield return Personal($"train:{node}", $"Талант подкласса · {PathTalents.Describe(node).Name}", new Decision.Train(node));
        if (hero.Level >= Auras.UnlockLevel)
            foreach (var aura in Auras.For(hero.InParty).Where(a => a != hero.ActiveSet.Aura))
                yield return Personal($"aura:{aura}", $"Аура · {Auras.Describe(aura).Name}", new Decision.Attune(aura));
        if (run.Atlas is { } city)
            foreach (var keepsake in city.Unlocked.Append(Keepsake.None).Where(k => k != hero.Keepsake).Order())
                yield return Personal($"carry:{keepsake}", $"Оберег · {Keepsakes.Describe(keepsake).Name}", new Decision.Carry(keepsake));

        for (int i = 0; i < shop.Products.Count; i++)
        {
            var item = shop.Products[i];
            if (hero.Gold >= item.Price)
                yield return Personal($"buy:{i}", $"Купить · {item.Name} · {item.Price} з.", new Decision.Buy(i));
        }

        foreach (var id in Enum.GetValues<SkillId>().Where(id => hero.Knows(id) && !hero.Skills.Contains(id)))
            for (int i = 0; i < hero.SkillSlots && i <= hero.Skills.Count; i++)
                yield return Personal($"set:{i}:{id}", $"В ячейку {i + 1} · {Skill.Get(id).Name}", new Decision.SetSkill(i, id));
        if (hero.Gold >= Shop.SkillPrice)
            foreach (var id in Skill.OrdinaryFor(hero).Where(id => !hero.Knows(id)))
                yield return Personal($"skill:{id}", $"Купить · {Skill.Get(id).Name} · {Shop.SkillPrice} з.", new Decision.BuySkill(id));

        foreach (var skill in hero.Skills.Where(id => !Skill.IsPartyOnly(id)))
        {
            var links = hero.Supports(skill);
            if (links.Length < hero.LinkSlots)
                foreach (var support in Enum.GetValues<Support>().Where(s => Skill.LinkBlock(s, skill, links, hero) == null))
                    yield return Personal($"link:{skill}:{support}", $"{Skill.Get(skill).Name} + {Skill.Describe(support).Name}",
                        new Decision.Link(support, skill));
            foreach (var support in links)
                yield return Personal($"unlink:{support}", $"Снять поддержку · {Skill.Describe(support).Name}", new Decision.Unlink(support));
            if (hero.Level < Facets.UnlockLevel) continue;
            var (first, second) = Facets.For(skill);
            foreach (var facet in new[] { first, second, Facet.None }.Where(f => f != hero.ActiveSet.FacetOf(skill)))
                yield return Personal($"facet:{skill}:{facet}", $"{Skill.Get(skill).Name} · {Facets.Describe(facet).Name}",
                    new Decision.Shape(skill, facet));
        }
    }

    private static IEnumerable<int> BagIndices(Character hero, int bagPage)
    {
        var bag = hero.Inventory.Bag;
        // Use absolute item positions even on older pages. A stale page must
        // never turn a sale into a sale of the item in the next window.
        int end = bag.Count - Math.Clamp(bagPage, 0, LastPage(hero)) * BagWindow;
        for (int i = end - 1; i >= Math.Max(0, end - BagWindow); i--)
            yield return i;
    }

    private static IEnumerable<BoardChoice> Bag(PartyCampaign run, int seat, int bagPage)
    {
        var hero = run.Heroes[seat];
        foreach (int i in BagIndices(hero, bagPage))
        {
            var item = hero.Inventory.Bag[i];
            string name = $"{i + 1} {item.Name}";
            foreach (var slot in Inventory.Slots(item))
                yield return new($"equip:{i}:{slot}", $"Надеть · {name} · {Labels.SlotName(slot)}",
                    new PartyDecision.Personal(seat, new Decision.Equip(i, slot)));
            yield return new($"sell:{i}", $"Продать · {name} · +{item.SellPrice} з.",
                new PartyDecision.Personal(seat, new Decision.Trade(i, false)));
            yield return new($"salvage:{i}", $"Разобрать · {name} · +{item.Salvage} оск.",
                new PartyDecision.Personal(seat, new Decision.Trade(i, true)));
            if (item.CanUpgrade && hero.Shards >= item.UpgradeCost)
                yield return new($"forge:{i}", $"Добавить свойство · {name} · {item.UpgradeCost} оск.",
                    new PartyDecision.Personal(seat, new Decision.Forge(i)));
            if (run.GiftId(seat, i) is not int gift) continue;
            for (int target = 0; target < run.Heroes.Count; target++)
                if (seat != target && run.Alive(target))
                    yield return new($"gift:{gift}:{target}", $"Подарить · {name} → герой {target + 1}",
                        new PartyDecision.OfferGift(seat, target, gift));
        }
        foreach (var (slot, item) in hero.Inventory.Equipped.OrderBy(p => p.Key))
            yield return new($"unequip:{slot}", $"Снять · {item.Name} · {Labels.SlotName(slot)}",
                new PartyDecision.Personal(seat, new Decision.Unequip(slot)));
    }
}

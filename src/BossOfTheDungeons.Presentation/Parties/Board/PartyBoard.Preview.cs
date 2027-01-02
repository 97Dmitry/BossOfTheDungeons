namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    // Only the host knows which talents, links or facets the current selection would remove.
    public static bool NeedsTrainingReview(string action) => action == "reset:path" ||
        action.StartsWith("path:", StringComparison.Ordinal) || action.StartsWith("train:", StringComparison.Ordinal) ||
        action.StartsWith("set:", StringComparison.Ordinal) || action.StartsWith("facet:", StringComparison.Ordinal);

    private static void Fit(Panel lines, Character hero, Item item, Item? original = null)
    {
        foreach (var slot in Inventory.Slots(item))
            lines.AddRange(GearInfo.Compare(hero, item, slot, original));
    }

    private static void SetInfo(Panel lines, Character hero, SkillSet set)
    {
        var stats = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, set.Aura);
        lines.Add($"{SkillSets.Name(set)} · {Auras.Describe(set.Aura).Name} · мана {stats.Mana}");
        foreach (var skill in set.Skills)
        {
            var links = set.Supports(skill);
            var plan = SkillPlan.Preview(hero, stats, skill, links, set.FacetOf(skill));
            lines.Add($"{Skill.Get(skill).Name} · {SkillScene.Summary(plan)} · {plan.TargetDescription}");
            if (SkillPreview.Spent(plan) is { } spent) lines.Add($"Расход · {spent}");
            if (links.Length > 0) lines.Add(string.Join(" + ", links.Select(s => Skill.Describe(s).Name)));
            if (plan.Facet != Facet.None) lines.Add($"Грань · {Facets.Describe(plan.Facet).Name}");
        }
    }

    private static void TalentInfo(Panel details, Character hero, Talent talent)
    {
        var branch = Talents.Branches.First(b => b.Nodes.Contains(talent));
        var rule = Talents.Rule(talent);
        details.Add($"{branch.Name} · 1 очко");
        details.Add(Talents.Describe(talent).Effect);
        if (TalentPreview.Caution(hero, talent) is { } warning) details.Add(warning);
        if (branch.Junction == talent && !hero.Has(branch.Root))
        {
            var sources = rule.Parents.Where(hero.Has).Select(id => Talents.Describe(id).Name);
            details.Add($"Переход · {string.Join(" / ", sources)}. «{Talents.Describe(branch.Root).Name}» можно взять позже.");
        }
        if (rule.Excludes is { } other)
            details.Add($"Станет недоступен талант «{Talents.Describe(other).Name}».");
        if (rule.Keystone)
            foreach (var next in Talents.Neighbours(branch))
                if (!hero.Has(next.Junction) && !Talents.CanReach(next.Junction, hero.Learned))
                    details.Add($"Откроется переход · {next.Name} → {Talents.Describe(next.Junction).Name}");
    }

    private static string[] PersonalPreview(PartyCampaign run, int seat, Decision action, string label)
    {
        var hero = run.Heroes[seat];
        var items = hero.Inventory;
        var shop = run.Shops[seat];
        var details = new Panel { label };

        void Learn(Character candidate) =>
            GearInfo.CompareBuild(details, hero, candidate, hero.Stats(), candidate.Stats(), [.. items.Equipped.Values]);

        void PreviewSkill(SkillId id, Support[] links, Facet? facet = null) =>
            SkillInfo.Append(details, hero, SkillPlan.Preview(hero, hero.Stats(), id, links, facet), links);

        switch (action)
        {
            case Decision.Buy buy:
                var item = shop.Products[buy.Index];
                details.Add($"Останется {hero.Gold - item.Price} з. Вещь попадёт в сумку.");
                Fit(details, hero, item);
                break;
            case Decision.Equip equip:
                details.AddRange(GearInfo.Compare(hero, items.Bag[equip.Index], equip.Slot));
                break;
            case Decision.Trade trade:
                details.Add("Вещь исчезнет из сумки. Вернуть её нельзя.");
                details.AddRange(GearInfo.Describe(items.Bag[trade.Index]));
                break;
            case Decision.Unequip remove:
                details.AddRange(GearInfo.Describe(items.Equipped[remove.Slot]));
                GearInfo.Changes(details, hero, items.Equipped.Where(pair => pair.Key != remove.Slot).Select(pair => pair.Value));
                break;
            case Decision.Forge upgrade:
                var basis = items.Bag[upgrade.Index];
                details.AddRange(GearInfo.Describe(basis));
                details.Add(upgrade.Replace is int replace
                    ? $"Вы потеряете свойство «{basis.Affixes[replace]}». Новое свойство игра выберет случайно из той же группы."
                    : $"Добавится случайное свойство. Лучший возможный ранг · T{basis.BestTier}.");
                break;
            case Decision.Inscribe rune:
                var original = items.Bag[rune.Index];
                var engraved = original with { Sigil = rune.Sigil };
                if (original.Sigil != Sigil.None) details.Add($"Прежняя руна «{Sigils.Describe(original.Sigil).Name}» исчезнет.");
                Fit(details, hero, engraved, original);
                break;
            case Decision.Transfer transfer:
                var target = items.Bag[transfer.Index];
                var donor = items.Bag[transfer.Donor];
                var plan = TransferPlan.Options(target, donor).Single(p => p.Source == transfer.Source && p.Replace == transfer.Replace);
                details.Add($"Предмет №{transfer.Donor + 1} исчезнет целиком. Вернуть его нельзя.");
                details.AddRange(GearInfo.Describe(donor));
                if (transfer.Replace is int old) details.Add($"Вы потеряете свойство «{target.Affixes[old]}».");
                details.Add("Перенесённое свойство закрепится навсегда.");
                Fit(details, hero, plan.Result, target);
                break;
            case Decision.Refine refine:
                EssencePreview(details, hero, EssencePlan.Create(items.Bag[refine.Index], refine.Affix, refine.Damage)!);
                break;
            case Decision.Temper temper:
                EssencePreview(details, hero, EssencePlan.Create(items.Bag[temper.Index], temper.Affix, null)!);
                break;
            case Decision.BuyPrayer or Decision.BuyRescue:
                details.AddRange(PrayerScreen.Offers(hero, shop).Single(o => o.Purchase == action).Details);
                break;
            case Decision.Rest:
                int life = hero.Stats().Life;
                details.Add($"Жизнь {hero.Health} → {Math.Min(life, hero.Health + life / 2)}");
                break;
            case Decision.Infuse flask:
                details.Add(Labels.Flask(hero, flask.Infusion));
                details.Add(Infusions.Describe(flask.Infusion).Effect);
                break;
            case Decision.SwitchSkills:
                details.Add("Сейчас");
                SetInfo(details, hero, hero.ActiveSet);
                if (hero.ReserveSet is { } reserve)
                {
                    details.Add("После смены");
                    SetInfo(details, hero, reserve);
                }
                else details.Add("Игра создаст копию первого набора и сразу переключится на неё.");
                break;
            case Decision.BuySkill skill:
                PreviewSkill(skill.Skill, []);
                details.Add("После покупки поставьте умение в ячейку.");
                break;
            case Decision.SetSkill set:
                if (SkillPreview.ReplacementWarning(hero.ActiveSet, set.Index) is { } warning)
                    details.Add(warning, Tone.Red);
                else if (set.Index < hero.Skills.Count)
                    details.Add($"Заменит «{Skill.Get(hero.Skills[set.Index]).Name}» в этом наборе.");
                PreviewSkill(set.Skill, [], Facet.None);
                break;
            case Decision.Shape shape:
                FacetPreview.Inspect(hero, shape.Skill, shape.Facet).Append(details, hero);
                break;
            case Decision.Link link:
                if (hero.Links.TryGetValue(link.Support, out var previous))
                    details.Add($"Поддержка снимется с умения «{Skill.Get(previous).Name}».");
                details.Add(Skill.Describe(link.Support).Effect);
                PreviewSkill(link.Skill, [.. hero.Supports(link.Skill), link.Support]);
                break;
            case Decision.Unlink unlink:
                var linked = hero.Links[unlink.Support];
                details.Add($"Поддержка снимется с умения «{Skill.Get(linked).Name}».");
                details.Add(Skill.Describe(unlink.Support).Effect);
                break;
            case Decision.Attune aura:
                details.Add(Auras.Describe(aura.Aura).Effect);
                var after = HeroStats.Calculate(hero, items.Equipped.Values, aura.Aura);
                GearInfo.RuneChanges(details, hero.Stats(), after);
                GearInfo.CompareBuild(details, hero, hero, hero.Stats(), after, [.. items.Equipped.Values]);
                break;
            case Decision.Learn learn:
                TalentInfo(details, hero, learn.Talent);
                Learn(hero.PreviewLearning(learn.Talent)!);
                break;
            case Decision.Specialize path:
                details.Add(Talents.Describe(path.Path).Effect);
                details.Add("До конца похода сменить подкласс нельзя.");
                TalentScreen.AppendPathItem(details, path.Path);
                PathScreen.Branches(details, path.Path);
                break;
            case Decision.Train train:
                var preview = PathPreview.Inspect(hero, train.Choice);
                details.Title(preview.Branch);
                preview.Append(details);
                Learn(hero.PreviewLearning(train.Choice)!);
                break;
            case Decision.Refund:
                details.Add($"Сбросятся все общие таланты. Развитие подкласса сохранится. Очков к возврату · {hero.Learned.Count}.");
                break;
            case Decision.RefundPath:
                PathRefund.Inspect(hero).Append(details);
                break;
            case Decision.Carry keepsake:
                details.Add(Keepsakes.Describe(keepsake.Keepsake).Effect);
                break;
        }
        return Text(details);
    }
}

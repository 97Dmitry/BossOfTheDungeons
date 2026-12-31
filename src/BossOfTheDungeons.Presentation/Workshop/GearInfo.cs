namespace BossOfTheDungeons.Presentation.Workshop;

internal enum FittingView { Both, Current, Candidate }

internal static class GearInfo
{
    public static Tone Color(Item item) => item.Rarity switch
    {
        ItemRate.Unique => Tone.Copper,
        ItemRate.Legendary => Tone.Violet,
        ItemRate.Rare => Tone.Gold,
        ItemRate.Magical => Tone.Blue,
        _ => Tone.Paper
    };

    public static Panel Describe(Item item, int? highlight = null)
    {
        string rarity = item.Rarity switch
        {
            ItemRate.Common => "Обычное",
            ItemRate.Magical => "Магическое",
            ItemRate.Rare => "Редкое",
            ItemRate.Legendary => "Реликвия",
            ItemRate.Unique => "Уникальное · запечатано",
            _ => throw new ArgumentOutOfRangeException(nameof(item))
        };
        string hands = item.Weapon switch
        {
            WeaponItemTypeEnum.TwoHanded => " · обе руки",
            WeaponItemTypeEnum.Shield => " · левая рука",
            WeaponItemTypeEnum.OneHanded => " · одна рука",
            _ => ""
        };
        var panel = new Panel
        {
            { $"{item.Name}  ·  ур. {item.Level}", Color(item) },
            { $"{rarity}  ·  {item.BaseName}{hands}", Tone.Dim },
            { $"Основа  {item.Base}", Tone.Teal }
        };
        for (int i = 0; i < item.Affixes.Length; i++)
        {
            var m = item.Affixes[i];
            if (item.Rarity == ItemRate.Unique)
            {
                panel.Add(m.ToString(), m.Value < 0 ? Tone.Red : Tone.Green);
                continue;
            }
            string label = m.IsPrefix ? "П" : "С";
            panel.Add($"{label} · {Tier(m.Tier)}  {m}{(m.Bound ? " ◆" : "")}",
                i == highlight ? Tone.Red : m.Bound ? Tone.Teal : Tone.Paper);
        }
        if (item.HasImprint) panel.Hint("◆ Закреплено навсегда.");
        if (item.Sigil != Sigil.None)
        {
            var rune = Sigils.Describe(item.Sigil);
            panel.Add($"Руна: {rune.Name} · {rune.Condition}", Tone.Violet);
            panel.Hint(rune.Bonus);
        }
        if (item.TemperedAffix is int tempered)
            panel.Add($"Закалка №{tempered + 1} · Кузня, перенос и руны закрыты навсегда.", Tone.Copper);
        else if (item.Refined) panel.Hint("Тип урона уже выбран. Закалить можно только урон T1.");
        else if (item.Sealed) panel.Add(item.Effect, Color(item));
        return panel;
    }

    public static string Tier(int tier) => tier == Modifier.ExceptionalTier ? "Особое" : $"T{tier}";

    public static Panel Compare(Character hero, Item item, Slot slot, Item? original = null)
    {
        var panel = Describe(item);
        var comparison = GearComparison.Create(hero, item, slot, original);
        panel.Space();
        panel.Title($"Примерка  ·  {Labels.SlotName(slot)}");
        Displaced(panel, hero, comparison);
        if (original != null) panel.Hint("Изменения относительно этой же вещи до ковки");
        var engraving = original != null && original.Sigil != item.Sigil ? item.Sigil : Sigil.None;
        AppendSets(panel, comparison.Sets, engraving);
        return panel;
    }

    private static void Displaced(Panel panel, Character hero, GearComparison comparison)
    {
        var gear = hero.Inventory.Equipped;
        var removed = comparison.Displaced.Where(gear.ContainsKey).Select(s => gear[s].Name).ToArray();
        if (removed.Length > 0) panel.Hint("Снимется: " + string.Join(", ", removed));
    }

    public static Page Fitting(Character hero, Item item, Slot slot, bool shopping, FittingView side)
    {
        var comparison = GearComparison.Create(hero, item, slot);
        var inventory = hero.Inventory;
        var current = new Panel();
        foreach (var old in comparison.Displaced)
        {
            if (inventory.Equipped.TryGetValue(old, out var worn))
                current.AddRange(Describe(worn));
            else current.Hint($"{Labels.SlotName(old)} · пусто");
        }
        var candidate = Describe(item);
        var changes = new Panel { { "ПОСЛЕ ЗАМЕНЫ", Tone.Copper } };
        AppendSets(changes, comparison.Sets);
        bool adjust = Inventory.Slots(item).Length > 1;
        string cost = shopping
            ? $"Золото {hero.Gold} · Цена {item.Price} · " + (hero.Gold < item.Price
                ? $"Нужно ещё {item.Price - hero.Gold}" : $"Останется {hero.Gold - item.Price}")
            : "Сравнение с вещью из сумки";
        return new Page($"Примерка · {Labels.SlotName(slot)}", [new("Назад")], _ => changes)
        {
            Adjust = adjust ? "слот" : null,
            Shortcuts = [Key.C],
            Tag = "БЕЗ ЗАМЕНЫ",
            Footer = (adjust ? "←→ слот  " : "") + "[ ] текст  Enter / Esc назад",
            Draw = view =>
            {
                view.Heading();
                view.Screen.Text(1, 1, view.Width - 2, cost, shopping && hero.Gold < item.Price ? Tone.Red : Tone.Gold, true);
                if (!view.Wide)
                {
                    string next = side switch
                    {
                        FittingView.Both => "надето",
                        FittingView.Current => "примерка",
                        _ => "обе вещи"
                    };
                    view.Controls = (adjust ? "←→ слот  " : "") + $"C {next}  [ ]  Esc назад";
                }
                if (view.Wide || side == FittingView.Both)
                {
                    view.Compare(2, current, candidate, changes);
                    return;
                }
                bool worn = side == FittingView.Current;
                view.Caption(2, 2, view.Width - 4, worn ? "НАДЕТО" : "ПРИМЕРКА", worn ? Tone.Copper : Tone.Teal);
                view.Details(0, 3, view.Width, view.Bottom - 3, (worn ? current : candidate).Concat(changes));
            }
        };
    }

    public static void RuneChanges(Panel panel, HeroStats before, HeroStats after, bool explain = true)
    {
        foreach (var rune in Sigils.All)
        {
            if (before.Has(rune) == after.Has(rune)) continue;
            var rule = Sigils.Describe(rune);
            if (after.Has(rune)) panel.Add($"Включится: {rule.Name}", Tone.Green);
            else panel.Add($"Погаснет: {rule.Name}", Tone.Red);
            if (explain) panel.Hint(rule.Condition);
        }
    }

    public static void Changes(Panel panel, Character hero, IEnumerable<Item> equipment) =>
        AppendSets(panel, GearComparison.CompareSets(hero, [.. hero.Inventory.Equipped.Values], [.. equipment]));

    internal static void UniqueChanges(Panel panel, HeroStats before, HeroStats after, Item[] worn, Item[] gear)
    {
        foreach (var item in gear.Concat(worn).Where(i => i.RequiredPath != Ascendancy.None).DistinctBy(i => i.Unique))
        {
            int count = gear.Count(i => i.Unique == item.Unique);
            int current = worn.Count(i => i.Unique == item.Unique);
            if (count == current) continue;
            if (after.Has(item.Unique) && !before.Has(item.Unique))
                panel.Add($"Включится: {item.Name}", Tone.Green);
            else if (!after.Has(item.Unique) && before.Has(item.Unique))
                panel.Add($"Погаснет: {item.Name}", Tone.Red);
            else if (count > current && !after.Has(item.Unique))
                panel.Hint($"Только характеристики. Для особого свойства нужен подкласс «{Talents.Describe(item.RequiredPath).Name}».");
            else if (after.Has(item.Unique))
                panel.Hint($"Особое свойство «{item.Name}» действует один раз. Эффект двух копий не суммируется.");
        }
    }

    public static void CompareForge(Panel panel, Character hero, Item original, Item result, Slot slot)
    {
        var comparison = GearComparison.Create(hero, result, slot, original);
        Displaced(panel, hero, comparison);
        AppendSets(panel, comparison.Sets);
    }

    internal static void AppendSets(Panel panel, IReadOnlyList<SetComparison> sets, Sigil engraving = Sigil.None)
    {
        foreach (var set in sets)
        {
            if (sets.Count > 1) panel.Space();
            string status = engraving == Sigil.None ? "" :
                set.After.Has(engraving) ? " · Руна действует" : " · Руна не действует";
            panel.Title(set.Title + status);
            panel.AddRange(set.Details);
        }
    }

    internal static void CompareBuild(Panel panel, Character hero, Character candidate, HeroStats before,
        HeroStats after, Item[] gear, Item[]? priorGear = null, SkillSet? set = null)
    {
        priorGear ??= [.. hero.Inventory.Equipped.Values];
        var gains = new List<string>();
        var losses = new List<string>();
        void Change(string stat, int diff, bool percent = false)
        {
            if (diff == 0) return;
            (diff > 0 ? gains : losses).Add($"{stat} {diff:+0;-0}{(percent ? "%" : "")}");
        }
        if (after.Initiative != before.Initiative)
            (after.Initiative > before.Initiative ? gains : losses).Add(
                $"инициатива {TacticalInfo.Speed(before.Initiative)} → {TacticalInfo.Speed(after.Initiative)}");
        Change("защита от замедления", after.SlowResistance - before.SlowResistance, true);
        Change("жизнь", after.Life - before.Life);
        Change("барьер", after.Barrier - before.Barrier);
        Change("мана", after.Mana - before.Mana);
        Change("мана за Удар", candidate.ManaGainWith(gear) - hero.ManaGainWith(priorGear));
        Change("мана за защиту", candidate.GuardManaGainWith(gear) - hero.GuardManaGainWith(priorGear));
        Change("Строй: барьер", after.ShieldLineBarrier - before.ShieldLineBarrier);
        Change("Рассечение по крови", after.GreatCutBonus - before.GreatCutBonus, true);
        Change("экономия маны", before.SkillCostModifier - after.SkillCostModifier);
        Change("броня", after.Defense.Armor - before.Defense.Armor);
        Change("сопр. магии", after.Defense.Magic - before.Defense.Magic, true);
        Change("сопр. хаосу", after.Defense.Chaos - before.Defense.Chaos, true);
        Change("сила", after.Strength - before.Strength);
        Change("ловкость", after.Dexterity - before.Dexterity);
        Change("инт.", after.Intelligence - before.Intelligence);
        Change("сила умений", after.Power - before.Power);
        Change("удары", after.HitBonus - before.HitBonus, true);
        Change("состояния", after.DotBonus - before.DotBonus, true);
        foreach (var type in DamageParts.Types)
        {
            Change(Labels.Damage(type), after.Added[type] - before.Added[type]);
            Change(Labels.Damage(type), after.Increased[type] - before.Increased[type], true);
        }
        Change("яд", after.PoisonOnHit - before.PoisonOnHit, true);
        Change("крит", after.CriticalChance - before.CriticalChance, true);
        Change("множитель крита", after.CriticalMultiplier - before.CriticalMultiplier, true);
        if (gains.Count > 0) panel.Add(string.Join(" · ", gains), Tone.Green);
        if (losses.Count > 0) panel.Add(string.Join(" · ", losses), Tone.Red);
        if (gains.Count + losses.Count == 0 && candidate == hero) panel.Hint("Характеристики не изменятся.");
        if (before.Blast != after.Blast) CompareBlasts(panel, before.Blast, after.Blast);
        if (before.Has(UniqueId.AshSeal) != after.Has(UniqueId.AshSeal))
            panel.Add(after.Has(UniqueId.AshSeal) ? "Поджог: огонь → хаос" : "Поджог: хаос → огонь", Tone.Violet);
        CompareSkills(panel, hero, candidate, before, after, gear, priorGear, set ?? hero.ActiveSet);
    }

    private static void CompareBlasts(Panel panel, DeathBlast before, DeathBlast after)
    {
        panel.Hint("Взрыв · доля здоровья павшего до защиты от хаоса");
        panel.Add($"Без ран: {before.Base} → {after.Base}%", Tone.Violet);
        if (after.Wounded > 0)
            panel.Add($"С раной: {before.Percent(poison: true)} → {after.Percent(poison: true)}%", Tone.Violet);
        if (after.Burning > 0)
            panel.Add($"Поджог: {before.Percent(burn: true)} → {after.Percent(burn: true)}%", Tone.Violet);
        if (after.Pyre > 0)
            panel.Add($"Ваш поджог: {before.Percent(marked: true)} → {after.Percent(marked: true)}%", Tone.Violet);
        if (after.Bleeding > 0)
            panel.Add($"Кровотечение: {before.Percent(bleed: true)} → {after.Percent(bleed: true)}%", Tone.Violet);
    }

    private static void CompareSkills(Panel panel, Character hero, Character candidate, HeroStats before, HeroStats after,
        Item[] gear, Item[] priorGear, SkillSet set)
    {
        bool shown = false;
        string perTick = "/такт";
        string unit = " т.";
        foreach (var id in set.Skills.Append(SkillId.Basic))
        {
            var links = set.Supports(id);
            var facet = set.FacetOf(id);
            var old = SkillPlan.Preview(hero, before, id, links, facet);
            var plan = SkillPlan.Preview(candidate, after, id, links, facet);
            var changes = new List<string>();
            if (old.Type != plan.Type) changes.Add($"{Labels.Damage(old.Type)} → {Labels.Damage(plan.Type)}");
            if (old.Hit != plan.Hit) changes.Add($"{old.Hit} → {plan.Hit}");
            if (plan.MagicToFire && (!old.MagicToFire || old.Parts != plan.Parts)) changes.Add(SkillInfo.Heat(plan));
            if (plan.BurnToPoison && !old.BurnToPoison && !plan.NoEffects) changes.Add("вместо поджога — яд");
            if (old.Parts[old.Type] != old.Hit || plan.Parts[plan.Type] != plan.Hit)
                foreach (var type in DamageParts.Types)
                    if (old.Parts[type] != plan.Parts[type])
                        changes.Add($"{Labels.Damage(type)} {old.Parts[type]} → {plan.Parts[type]}");
            void Change(string name, int from, int to, string suffix = "")
            {
                if (from != to) changes.Add($"{name} {from} → {to}{suffix}");
            }
            if (old.SlowDuration != plan.SlowDuration)
                changes.Add($"замедление {TacticalInfo.Time(old.SlowDuration)} → {TacticalInfo.Time(plan.SlowDuration)} т.");
            Change("ударов", old.Hits, plan.Hits);
            Change("похищение", old.Leech, plan.Leech, "%");
            Change("барьер", old.TalentBarrierPercent, plan.TalentBarrierPercent, "%");
            if (after.CriticalChance > 0) Change("крит", old.ExtraCriticalChance, plan.ExtraCriticalChance, " п. п.");
            if (old.Cull != plan.Cull) changes.Add(plan.Cull ? "+казнь" : "−казнь");
            var prior = SkillInfo.Conditions(hero, old, before.CriticalChance, priorGear).ToArray();
            var next = SkillInfo.Conditions(candidate, plan, after.CriticalChance, gear).ToArray();
            if (prior.Length + next.Length > 0) Change("срок", old.Duration, plan.Duration, unit);
            foreach (var key in prior.Union(next))
            {
                var (condition, effect) = key;
                string name = (condition == "При попадании" ? "" : condition + ": ") + Labels.StatusName(effect);
                int previous = prior.Count(e => e == key);
                int current = next.Count(e => e == key);
                if (current == 0) changes.Add($"−{name}");
                else if (previous == 0) changes.Add($"+{name}" + (plan.Power(effect) > 0
                    ? $" {plan.Power(effect)}{perTick} · {plan.Duration}{unit}" : ""));
                else Change(name, old.Power(effect), plan.Power(effect), perTick);
                if (Math.Max(previous, current) > 1) Change("доз яда", previous, current);
            }
            if (old.Cost != plan.Cost || old.LifeCost != plan.LifeCost)
                changes.Add($"{Labels.Cost(old)} → {Labels.Cost(plan)}");
            if (plan.Cost > after.Mana && (old.Cost <= before.Mana || changes.Count > 0))
                changes.Add("не хватит маны");
            if (changes.Count == 0) continue;
            if (!shown) panel.Hint("За попадание до учёта защиты");
            shown = true;
            panel.Add($"{Skill.Get(id).Name}: {string.Join(" · ", changes)}",
                plan.Cost > after.Mana ? Tone.Red : Tone.Blue);
        }
    }
}

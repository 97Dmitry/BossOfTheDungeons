namespace BossOfTheDungeons.Presentation.Workshop;

internal sealed class EssenceScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;

    public static void Stock(Panel panel, Character hero)
    {
        panel.Title($"Эссенции · с этажа {Essence.FirstFloor}");
        foreach (var e in Essence.All)
            panel.Add($"{e.Name}: {hero.EssenceCount(e.Type)} · {Bestiary.Get(e.Source).Name} · {Atlas.Describe(e.District).Name}");
    }

    public static void Drops(Panel panel, Rewards prize, bool lost = false)
    {
        foreach (var type in prize.Essences)
            panel.Add($"{(lost ? "Утрачена эссенция" : "Эссенция")}: {Essence.All.Single(e => e.Type == type).Name}",
                lost ? Tone.Dim : Tone.Copper);
    }

    public void Open(int index, Slot slot)
    {
        var item = Hero.Inventory.Bag[index];
        var selection = new GearSelection(session.Run.History.Count, index, item, slot);
        string? Blocked(Modifier mod, int i)
        {
            if (mod.Bound) return "Свойство закреплено.";
            if (mod.IsPrefix != (item.Type == ItemTypeEnum.Weapon))
                return item.Type == ItemTypeEnum.Weapon ? "Выберите префикс." : "Выберите суффикс.";
            if (item.Refined && EssencePlan.Create(item, i, null) == null)
                return "Тип урона уже выбран. Закалить можно только урон T1.";
            return null;
        }
        var options = item.Affixes.Select((mod, i) => new Option($"№{i + 1} · {mod}", GearInfo.Tier(mod.Tier),
            Blocked: Blocked(mod, i))).ToArray();
        var page = new Page("Эссенции · свойство", options, i =>
        {
            var panel = GearInfo.Describe(item, i);
            panel.Space();
            panel.Hint("Изменится только выбранное свойство. Руна и закреплённое свойство сохранятся.");
            Stock(panel, Hero);
            return panel;
        });
        int affix = 0;
        while ((affix = Menu.Choose(page, affix)) >= 0)
            if (Choose(selection, affix)) return;
    }

    private bool Choose(GearSelection selection, int affix)
    {
        var item = selection.Item;
        var plans = Essence.All.Select(e => EssencePlan.Create(item, affix, e.Type))
            .Append(EssencePlan.Create(item, affix, null)).ToArray();
        var options = Essence.All.Select((e, i) => new Option(e.Name, $"есть: {Hero.EssenceCount(e.Type)}", Tone.Teal,
            item.Refined ? "Тип для этой вещи уже выбирали." : plans[i] == null ? "Такое свойство уже есть." : null)).ToList();
        options.Add(new("Закалка", "навсегда", Tone.Ember, plans[^1] == null ? "Нужно свойство урона ранга T1." : null));
        var page = new Page($"Эссенции · №{affix + 1}", options, i =>
        {
            if (plans[i] is { } plan) return Terms(plan);
            var panel = GearInfo.Describe(item, affix);
            Stock(panel, Hero);
            return panel;
        })
        { Tag = "ENTER · ПРИМЕРКА" };
        int selected = item.Refined ? options.Count - 1 : 0;
        while ((selected = Menu.Choose(page, selected)) >= 0)
            if (Preview(selection, plans[selected]!)) return true;
        return false;
    }

    private Panel Terms(EssencePlan plan)
    {
        var e = plan.Material;
        var panel = new Panel
        {
            { $"№{plan.Affix + 1} · {plan.Original.Affixes[plan.Affix]}", Tone.Gold },
            { $"Эссенция «{e.Name}»: {Hero.EssenceCount(e.Type)}/{plan.Units} · Осколки: {Hero.Shards}/{plan.Shards}",
                plan.CanPay(Hero) ? Tone.Teal : Tone.Red },
            { $"{Bestiary.Get(e.Source).Name} · шанс {Essence.Chance}% · {Atlas.Describe(e.District).Name}", Tone.Dim }
        };
        panel.Title(plan.Temper ? "Закалка · один случайный исход" : "Перековка · случайный ранг и сила");
        foreach (var band in plan.Bands)
        {
            string amount = band.Minimum == band.Maximum ? $"+{band.Minimum}" : $"+{band.Minimum}…{band.Maximum}";
            string unit = plan.Original.Affixes[plan.Affix].IsPrefix ? "" : "%";
            string same = plan.Temper && band.Tier == 1 ? " · без изменения" : "";
            panel.Add($"{band.Chance}% · {GearInfo.Tier(band.Tier)} · {amount}{unit}{same}", band.Tier == 4 ? Tone.Red : Tone.Paper);
        }
        if (plan.Temper) panel.Add("При любом исходе вещь запечатается навсегда. Её нельзя будет перековать, перенести с неё свойство или сменить руну.", Tone.Red);
        else panel.Hint("Тип урона можно выбрать один раз на вещь. В пределах ранга все значения одинаково вероятны.");
        return panel;
    }

    private bool Preview(GearSelection selection, EssencePlan plan)
    {
        var slot = selection.Slot;
        var slots = Inventory.Slots(plan.Original);
        var results = GearComparison.Outcomes(plan).ToArray();
        var options = results.Select(outcome =>
        {
            var mod = outcome.Result.Affixes[plan.Affix];
            return new Option(GearInfo.Tier(mod.Tier), $"+{mod.Value}{(mod.IsPrefix ? "" : "%")}", Tone.Teal);
        }).ToList();
        options.Add(new(plan.Temper ? "Закалить" : "Перековать", $"{plan.Shards} оск.", Tone.Gold,
            plan.CanPay(Hero) ? null : "Не хватает эссенций или осколков."));
        Page Create() => new($"Примерка · {Labels.SlotName(slot)}", options, i =>
        {
            if (i == results.Length) return Terms(plan);
            var (result, chance, bound) = results[i];
            var panel = new Panel
            {
                { $"До: {plan.Original.Affixes[plan.Affix]}", Tone.Dim },
                { $"После: {result.Affixes[plan.Affix]}", Tone.Gold },
                bound == "" ? $"Шанс {chance}%. Исход случаен." : $"Шанс ранга {chance}% · {bound} значение"
            };
            GearInfo.CompareForge(panel, Hero, plan.Original, result, slot);
            return panel;
        })
        {
            Tag = plan.Material.Name,
            Adjust = slots.Length > 1 ? "слот" : null,
            Header = new Panel { $"↑↓ исход · {options.Count} — к оплате" }
        };
        int selected = 0;
        while ((selected = Menu.Choose(Create, selected, slots.Length > 1 ? (_, _) => slot = slots.Single(s => s != slot) : null)) >= 0)
        {
            if (selected != results.Length) continue;
            if (!Menu.Confirm(plan.Temper ? "Закалить вещь?" : "Перековать свойство?", Confirmation(plan), "Подтвердить")) continue;
            if (!(selection with { Slot = slot }).Verify(session)) return true;
            if (!session.Play(plan.Order(selection.Index))) return false;
            Menu.Show(plan.Temper ? "Закалка завершена" : "Свойство заменено", GearInfo.Describe(Hero.Inventory.Bag[selection.Index]));
            return true;
        }
        return false;
    }

    private static Panel Confirmation(EssencePlan plan)
    {
        var panel = new Panel
        {
            $"{plan.Original.Name} · №{plan.Affix + 1}",
            $"«{plan.Material.Name}» ×{plan.Units} · {plan.Shards} оск."
        };
        if (plan.Temper)
        {
            // A direct numeric shortcut can skip the list of outcomes altogether.
            var old = plan.Original.Affixes[plan.Affix];
            var worst = plan.Bands.Single(b => b.Tier == 4);
            string unit = old.IsPrefix ? "" : "%";
            panel.Add($"{worst.Chance}%: +{old.Value}{unit} → +{worst.Minimum}{unit} (T4)", Tone.Red);
            panel.Add("Кузня, перенос и руны закроются навсегда.", Tone.Red);
        }
        else
        {
            panel.Add(string.Join(" · ", plan.Bands.Select(b => $"T{b.Tier}: {b.Chance}%")) + " · сила случайна");
            panel.Add("Смена типа урона — раз на вещь.", Tone.Red);
        }
        return panel;
    }
}

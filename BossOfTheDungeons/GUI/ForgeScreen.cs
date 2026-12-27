namespace BossOfTheDungeons.GUI;

internal sealed class ForgeScreen(Session session)
{
    private Character Hero => session.Hero;
    private IReadOnlyList<Item> Bag => Hero.Inventory.Bag;
    private Menu Menu => session.Menu;

    public int Open(int index, Slot slot)
    {
        int selected = 0;
        while (!Menu.Exiting)
        {
            var item = Bag[index];
            string? Cost(int cost) => Hero.Shards < cost ? "Не хватает осколков." : null;
            var choices = new List<Option>
            {
                new("Добавить свойство", $"{item.UpgradeCost} оск.", Tone.Teal,
                    item.CanUpgrade ? Cost(item.UpgradeCost) : "Уже четыре свойства.")
            };
            for (int i = 0; i < item.Affixes.Length; i++)
                choices.Add(new($"Заменить №{i + 1}", $"{ItemGenerator.ReforgeCost} оск.",
                    Blocked: item.Affixes[i].Bound ? "Свойство закреплено." : Cost(ItemGenerator.ReforgeCost)));
            choices.Add(new("Перенос свойства", $"{TransferPlan.Cost} оск.", Tone.Gold,
                item.HasImprint ? "На вещи уже закреплено свойство." : Bag.Count < 2
                    ? "Положите в сумку ещё одну вещь." : Cost(TransferPlan.Cost)));
            selected = Menu.Choose(new Page("Кузня", choices, i => Describe(item, i))
            { Tag = $"ОСКОЛКИ  {Hero.Shards}" }, selected);
            if (selected < 0) break;
            if (selected == choices.Count - 1)
            {
                if (Transfer(index, slot) is int remaining) return remaining;
                continue;
            }
            if (selected > 0 && !Menu.Confirm("Перековка",
                    $"Потратить {ItemGenerator.ReforgeCost} оск. и потерять «{item.Affixes[selected - 1]}»?", "Заменить"))
                continue;
            session.Play(new Decision.Forge(index, selected == 0 ? null : selected - 1));
        }
        return index;
    }

    private static Panel Describe(Item item, int choice)
    {
        var info = GearInfo.Describe(item, choice - 1);
        info.Space();
        if (choice == 0)
        {
            info.Hint($"Случайное свойство, лучший ранг на этой основе — T{item.BestTier}. Третье свойство сделает предмет редким.");
            info.Hint("П — префикс · С — суффикс · T1 — лучший ранг.");
        }
        else if (choice > item.Affixes.Length)
        {
            info.Add("Закрепите одно свойство другой вещи без изменения его силы. Та вещь исчезнет.", Tone.Gold);
            info.Hint($"На этой основе допустимы свойства от T4 до T{item.BestTier}. Закреплённое свойство нельзя заменить или перенести снова.");
        }
        else if (!item.Affixes[choice - 1].Bound)
            info.Add($"Заменится только свойство «{item.Affixes[choice - 1]}». Группа останется той же.", Tone.Red);
        return info;
    }

    private int? Transfer(int index, Slot slot)
    {
        var target = Bag[index];
        var donors = Enumerable.Range(0, Bag.Count).Where(i => i != index).ToArray();
        var plans = donors.Select(i => TransferPlan.Options(target, Bag[i]).ToArray()).ToArray();
        var options = donors.Select((d, i) => new Option(Bag[d].Name, $"ур. {Bag[d].Level}", GearInfo.Color(Bag[d]),
            plans[i].Length > 0 ? null : Bag[d].Relic != Relic.None ? "Реликвия запечатана."
            : $"Нет подходящего свойства. Нужен совместимый префикс или суффикс, не сильнее T{target.BestTier}.")).ToArray();
        var page = new Page("Перенос · какую вещь разобрать?", options, i =>
        {
            var info = GearInfo.Describe(Bag[donors[i]]);
            info.Space();
            info.Title($"Основа: {target.Name}");
            info.Hint("Вы сможете примерить результат до разборки.");
            return info;
        });
        int selected = 0;
        while ((selected = Menu.Choose(page, selected)) >= 0)
        {
            int donor = donors[selected];
            var plan = Preview(index, donor, plans[selected], slot);
            if (plan == null) continue;
            if (session.Play(new Decision.Transfer(index, donor, plan.Source, plan.Replace)))
                return donor < index ? index - 1 : index;
        }
        return null;
    }

    private TransferPlan? Preview(int index, int donor, TransferPlan[] plans, Slot slot)
    {
        var source = Bag[donor];
        var choices = plans.Select(p => new Option($"№{p.Source + 1} → " +
            (p.Replace is int r ? $"вместо №{r + 1}" : "добавить"), $"T{source.Affixes[p.Source].Tier}")).ToArray();
        var page = new Page("Перенос · результат", choices, i =>
        {
            var plan = plans[i];
            var panel = GearInfo.Compare(Hero, plan.Result, slot);
            if (plan.Replace is int old) panel.Add($"Утрата: {Bag[index].Affixes[old]}", Tone.Red);
            return panel;
        })
        { Tag = $"{TransferPlan.Cost} ОСК." };
        int selected = Menu.Choose(page);
        if (selected < 0) return null;
        var chosen = plans[selected];
        string loss = chosen.Replace is int r ? $" вместо «{Bag[index].Affixes[r]}»" : "";
        return Menu.Confirm("Закрепить свойство?",
            $"Разобрать «{source.Name}» за {TransferPlan.Cost} оск. и закрепить «{source.Affixes[chosen.Source]}»{loss} на предмете «{Bag[index].Name}»? Отменить перенос нельзя.",
            "Перенести") ? chosen : null;
    }
}

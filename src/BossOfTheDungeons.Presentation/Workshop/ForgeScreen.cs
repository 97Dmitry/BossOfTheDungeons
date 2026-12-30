namespace BossOfTheDungeons.Presentation.Workshop;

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
            int transfer = choices.Count;
            choices.Add(new("Перенос свойства", $"{TransferPlan.Cost} оск.", Tone.Gold,
                item.HasImprint ? "На вещи уже закреплено свойство." : Bag.Count < 2
                    ? "Положите в сумку ещё одну вещь." : Cost(TransferPlan.Cost)));
            if (Sigils.Accepts(item))
                choices.Add(new(item.Sigil == Sigil.None ? "Нанести руну" : "Заменить руну", $"{Sigils.Cost} оск.", Tone.Violet,
                    session.Run.Cleared < Sigils.UnlockFloor ? $"Победите хранителя на этаже {Sigils.UnlockFloor}." : Cost(Sigils.Cost)));
            int essence = choices.Count;
            choices.Add(new("Эссенции", "примерка", Tone.Copper,
                EssencePlan.Accepts(item) ? null : "Нужен редкий клинок, секира, амулет или кольцо ур. 15–24."));
            selected = Menu.Choose(new Page("Кузня", choices, i => Describe(item, i, essence))
            { Tag = $"ОСКОЛКИ  {Hero.Shards}" }, selected);
            if (selected < 0) break;
            if (selected == essence)
            {
                new EssenceScreen(session).Open(index, slot);
                if (Bag[index].Sealed) return index;
                continue;
            }
            if (selected > transfer)
            {
                Inscribe(index, slot);
                continue;
            }
            if (selected == transfer)
            {
                if (Transfer(index, slot) is int remaining) return remaining;
                continue;
            }
            if (selected > 0 && !Menu.Confirm("Перековка",
                    $"За {ItemGenerator.ReforgeCost} оск. свойство «{item.Affixes[selected - 1]}» заменится случайным. Отменить замену нельзя.", "Заменить"))
                continue;
            session.Play(new Decision.Forge(index, selected == 0 ? null : selected - 1));
        }
        return index;
    }

    private Panel Describe(Item item, int choice, int essence)
    {
        var info = GearInfo.Describe(item, choice - 1);
        info.Space();
        if (choice == 0)
        {
            info.Hint($"Новое свойство выпадет случайно. Лучший ранг для этой основы — T{item.BestTier}. С третьим свойством вещь станет редкой.");
            info.Hint("П — префикс · С — суффикс · T1 — лучший обычный ранг.");
        }
        else if (choice == essence)
        {
            if (!item.Refined) info.Add("Выберите тип урона взамен одного свойства. Это можно сделать лишь раз на вещь.", Tone.Teal);
            info.Add("Закалка урона T1 может ослабить вещь. При любом исходе вещь запечатается навсегда.", Tone.Red);
            info.Hint("Для примерки не нужны ни эссенции, ни осколки.");
            EssenceScreen.Stock(info, Hero);
        }
        else if (choice == item.Affixes.Length + 2)
        {
            info.Add("Одна руна на вещь. Для неё не нужна свободная ячейка свойства.", Tone.Violet);
            info.Hint("Условие руны учитывает всё надетое снаряжение. Эффекты одинаковых рун не складываются.");
        }
        else if (choice > item.Affixes.Length)
        {
            info.Add("Перенесите одно свойство с другой вещи. Его сила сохранится, а та вещь исчезнет.", Tone.Gold);
            info.Hint($"На этой основе допустимы свойства от T4 до T{item.BestTier}. Закреплённое свойство нельзя заменить или перенести снова.");
        }
        else if (!item.Affixes[choice - 1].Bound)
            info.Add($"Заменится только свойство «{item.Affixes[choice - 1]}». Группа останется той же.", Tone.Red);
        return info;
    }

    private void Inscribe(int index, Slot slot)
    {
        var item = Bag[index];
        var choices = Sigils.All.Select(s => new Option(Sigils.Describe(s).Name,
            item.Sigil == s ? "есть" : "", Tone.Violet, item.Sigil == s ? "Руна уже на вещи." : null)).ToArray();
        int selected = 0;
        while (!Menu.Exiting)
        {
            selected = Menu.Choose(new Page($"Руны · {Labels.SlotName(slot)}", choices, i =>
            {
                var rune = Sigils.All[i];
                var rule = Sigils.Describe(rune);
                var gear = Hero.Inventory.Preview(item with { Sigil = rune }, slot).ToArray();
                var after = HeroStats.Calculate(Hero, gear);
                var panel = new Panel();
                panel.Add(after.Has(rune) ? "◆ Действует при примерке" : "◇ Условие не выполнено",
                    after.Has(rune) ? Tone.Green : Tone.Dim);
                panel.Title(rule.Condition);
                panel.Add(rule.Bonus);
                if (gear.Count(g => g.Sigil == rune) > 1) panel.Hint("Вторая такая руна не усилит эффект.");
                panel.Space();
                panel.Hint("Если надеть эту вещь");
                GearInfo.Changes(panel, Hero, gear);
                return panel;
            })
            {
                Header = new Panel { { $"{item.Name} · {Sigils.Cost} оск.", Tone.Gold } },
                Tag = $"ОСКОЛКИ  {Hero.Shards}"
            }, selected);
            if (selected < 0) return;
            var pick = Sigils.All[selected];
            var confirm = new Panel { { $"{item.Name} · {Sigils.Cost} оск.", Tone.Gold }, Sigils.Describe(pick).Name };
            if (item.Sigil != Sigil.None) confirm.Add($"Утрата: {Sigils.Describe(item.Sigil).Name}", Tone.Red);
            confirm.Hint("Свойства сохранятся. Вещь останется в сумке.");
            if (Menu.Confirm("Нанести руну?", confirm, "Нанести"))
            {
                session.Play(new Decision.Inscribe(index, pick));
                return;
            }
        }
    }

    private int? Transfer(int index, Slot slot)
    {
        var target = Bag[index];
        var donors = Enumerable.Range(0, Bag.Count).Where(i => i != index).ToArray();
        var plans = donors.Select(i => TransferPlan.Options(target, Bag[i]).ToArray()).ToArray();
        var options = donors.Select((d, i) => new Option(Bag[d].Name, $"ур. {Bag[d].Level}", GearInfo.Color(Bag[d]),
            plans[i].Length > 0 ? null : Bag[d].Sealed ? "Предмет запечатан."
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
            $"Перенос необратим. Вы потратите {TransferPlan.Cost} оск. Вещь «{source.Name}» исчезнет. На предмете «{Bag[index].Name}» закрепится свойство «{source.Affixes[chosen.Source]}»{loss}.",
            "Перенести") ? chosen : null;
    }
}

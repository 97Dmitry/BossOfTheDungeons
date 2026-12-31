namespace BossOfTheDungeons.Presentation.Workshop;

internal sealed class GearScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;
    private Inventory Inventory => Hero.Inventory;

    public void Bag() => Browse(Inventory.Bag, shopping: false);
    public void Shop() => Browse(session.Run.Shop.Products, shopping: true);
    public void Inspect(int index) => Edit(index, Inventory.PreferredSlot(Inventory.Bag[index]));

    private void Browse(IReadOnlyList<Item> items, bool shopping)
    {
        int index = shopping ? 0 : items.Count - 1;
        string title = shopping ? "Лавка у спуска" : "Сумка и кузня";
        GearSelection[] previous = [];
        while (!Menu.Exiting)
        {
            if (items.Count == 0 && !shopping)
            {
                Menu.Show(title, new Panel { "Сумка пуста." });
                return;
            }
            int revision = session.Run.History.Count;
            var offers = items.ToArray();
            var picks = offers.Select((item, i) => i < previous.Length && previous[i].IsCurrent(session.Run, offers)
                ? previous[i] : new GearSelection(revision, i, item, Inventory.PreferredSlot(item))).ToArray();
            previous = picks;
            void Adjust(int i, int _)
            {
                if (i < picks.Length)
                    picks[i] = picks[i] with { Slot = OtherSlot(offers[i], picks[i].Slot) };
            }
            var choices = offers.Select(item => new Option(item.Name, shopping ? $"{item.Price} з." : $"ур. {item.Level}",
                GearInfo.Color(item), shopping && Hero.Gold < item.Price ? "Не хватает золота." : null)).ToList();
            if (shopping) choices.Add(new("Купить умения", $"{Domain.Trading.Shop.SkillPrice} з.", Tone.Teal));
            if (shopping && PrayerScreen.Unlocked(session.Run))
                choices.Add(new("Молитвы", Color: Tone.Violet));
            Page Create()
            {
                var header = Labels.Overview(Hero);
                if (shopping)
                    header.Add($"C сравнить   ·   Золото {Hero.Gold}   ·   Enter купить в сумку", Tone.Copper,
                        $"C сравнить   ·   Золото {Hero.Gold}");
                else
                    header.Add("C сравнить   E надеть   F кузня   R продать   X разобрать", Tone.Copper,
                        "C сравнить  E надеть  F кузня  R / X");
                return new Page(title, choices, i =>
                {
                    if (i > offers.Length)
                    {
                        var stock = new Panel { "При входе в зал выберите одну молитву на бой." };
                        PrayerScreen.Stock(stock, Hero);
                        stock.Hint("Enter — узнать условия и цены или пополнить запас.");
                        return stock;
                    }
                    if (i == offers.Length)
                        return new Panel { "Герой любого класса может изучить обычные умения.",
                            "Купленное умение доступно в обоих наборах. В лагере нажмите 2 и выберите место на панели.",
                            "Редкие умения можно получить за победы над врагами." };
                    var panel = GearInfo.Compare(Hero, offers[i], picks[i].Slot);
                    panel.Space();
                    panel.Hint(shopping ? "Enter — купить в сумку." : "Enter — все действия с вещью.");
                    return panel;
                })
                {
                    Header = header,
                    Aside = i => i < offers.Length ? Illustrations.Gear(offers[i]) : null,
                    Shortcuts = shopping ? [Key.C] : [Key.C, Key.E, Key.F, Key.R, Key.X],
                    Adjust = offers.Any(item => Inventory.Slots(item).Length > 1) ? "слот" : null,
                    Tag = $"{offers.Length} ПРЕДМ."
                };
            }
            var (chosen, key) = Menu.Select(Create, index, Adjust);
            index = chosen;
            if (index < 0) return;
            if (index >= offers.Length)
            {
                if (key == Key.C) continue;
                if (index == offers.Length) BuySkills();
                else PrayerScreen.Shop(session);
                continue;
            }
            var selection = picks[index];
            var (_, _, item, slot) = selection;
            if (!selection.Verify(session, shopping)) return;
            if (key == Key.C)
            {
                FittingView side = FittingView.Both;
                while (Menu.Select(() => GearInfo.Fitting(Hero, item, picks[index].Slot, shopping, side), 0,
                    (_, delta) => Adjust(index, delta)).Key == Key.C)
                    side = side switch
                    {
                        FittingView.Both => FittingView.Current,
                        FittingView.Current => FittingView.Candidate,
                        _ => FittingView.Both
                    };
                continue;
            }
            if (shopping)
            {
                if (!Menu.Confirm("Покупка", $"{item.Name} за {item.Price} золота. Предмет попадёт в сумку.", "Купить"))
                    continue;
                if (!selection.Verify(session, shopping)) return;
                if (session.Play(new Decision.Buy(index))) Edit(Inventory.Bag.Count - 1, slot);
            }
            else
            {
                switch (key)
                {
                    case Key.E:
                        session.Play(new Decision.Equip(index, slot));
                        break;
                    case Key.F:
                        if (item.Sealed)
                        {
                            Menu.Show("Кузня", new Panel { "Запечатанный предмет нельзя перековать." });
                            continue;
                        }
                        index = new ForgeScreen(session).Open(index, slot);
                        break;
                    case Key.R or Key.X:
                        if (!Trade(selection, key == Key.X)) continue;
                        break;
                    default:
                        picks[index] = selection with { Slot = Edit(index, slot) };
                        break;
                }
            }
            if (items.Count == 0 && !shopping) return;
        }
    }

    private void BuySkills()
    {
        const int price = Domain.Trading.Shop.SkillPrice;
        var skills = Skill.OrdinaryFor(Hero);
        int selected = 0;
        while (!Menu.Exiting)
        {
            var choices = skills.Select(id => Hero.Knows(id)
                ? new Option(Skill.Get(id).Name, "изучено", Tone.Dim, "Уже изучено.")
                : new Option(Skill.Get(id).Name, $"{price} з.", Tone.Teal,
                    Hero.Gold < price ? "Не хватает золота." : null)).ToArray();
            selected = Menu.Choose(new Page("Купить умения", choices, i =>
            {
                var panel = new Panel();
                var plan = SkillPlan.Preview(Hero, Hero.Stats(), skills[i], [], Facet.None);
                SkillInfo.Append(panel, Hero, plan, []);
                panel.Hint("Умение откроется в обоих наборах. Добавьте его на панель в лагере.");
                return panel;
            })
            {
                Tag = $"Золото {Hero.Gold}",
                Aside = i => SkillScene.Portrait(skills[i])
            }, selected);
            if (selected < 0) return;
            var id = skills[selected];
            if (Menu.Confirm("Изучить умение", $"«{Skill.Get(id).Name}» за {price} золота. Чтобы поставить на панель, откройте в лагере «Умения».", "Купить"))
                session.Play(new Decision.BuySkill(id));
        }
    }

    private bool Trade(GearSelection selection, bool salvage)
    {
        var item = selection.Item;
        string action = salvage ? "Разобрать" : "Продать";
        string value = salvage ? $"{item.Salvage} оск." : $"{item.SellPrice} з.";
        return Menu.Confirm(action, $"{action} «{item.Name}»? Вы получите {value} Вернуть вещь нельзя.", action)
            && selection.Verify(session) && session.Play(new Decision.Trade(selection.Index, salvage));
    }

    private static Slot OtherSlot(Item item, Slot current) =>
        Inventory.Slots(item).FirstOrDefault(slot => slot != current, current);

    private Slot Edit(int index, Slot slot)
    {
        int start = 0;
        while (!Menu.Exiting && (uint)index < Inventory.Bag.Count)
        {
            int revision = session.Run.History.Count;
            var item = Inventory.Bag[index];
            Page Create()
            {
                Option[] choices =
                [
                    new($"Надеть: {Labels.SlotName(slot)}", Color: Tone.Teal),
                    new("Кузня", Blocked: item.Sealed ? "Запечатанный предмет нельзя перековать." : null),
                    new("Продать", $"+{item.SellPrice} з.", Tone.Gold),
                    new("Разобрать", $"+{item.Salvage} оск.", Tone.Red)
                ];
                return new Page("Сумка", choices, i =>
                {
                    if (i == 0) return GearInfo.Compare(Hero, item, slot);
                    var panel = GearInfo.Describe(item);
                    panel.Space();
                    panel.Hint(i == 1 ? "Добавьте свойство, замените его случайным или перенесите с другой вещи."
                        : "Предмет исчезнет навсегда.");
                    return panel;
                })
                {
                    Header = Labels.Overview(Hero),
                    Aside = _ => Illustrations.Gear(item),
                    Adjust = Inventory.Slots(item).Length > 1 ? "слот" : null
                };
            }
            start = Menu.Choose(Create, start, (_, _) => slot = OtherSlot(item, slot));
            var selection = new GearSelection(revision, index, item, slot);
            if (start < 0 || !selection.Verify(session)) break;
            switch (start)
            {
                case 0:
                    session.Play(new Decision.Equip(index, slot));
                    return slot;
                case 1:
                    index = new ForgeScreen(session).Open(index, slot);
                    break;
                case 2 or 3:
                    if (Trade(selection, start == 3)) return slot;
                    break;
            }
        }
        return slot;
    }

    public void Equipment()
    {
        int selected = 0;
        var slots = Enum.GetValues<Slot>();
        var gear = Inventory.Equipped;
        while (!Menu.Exiting)
        {
            // Keep the original bag indices: identical rings still represent distinct choices.
            int revision = session.Run.History.Count;
            var matches = slots.ToDictionary(s => s, _ => new List<GearSelection>());
            for (int i = Inventory.Bag.Count - 1; i >= 0; i--)
                foreach (var slot in Inventory.Slots(Inventory.Bag[i]))
                    matches[slot].Add(new(revision, i, Inventory.Bag[i], slot));
            var options = slots.Select(s =>
            {
                var item = gear.GetValueOrDefault(s);
                bool occupied = s == Slot.Weapon2 && gear.GetValueOrDefault(Slot.Weapon1)?.Weapon == WeaponItemTypeEnum.TwoHanded;
                bool available = matches[s].Count > 0;
                return new Option(Labels.SlotName(s), item?.BaseName ?? (occupied ? "занято" : available ? "◇" : "·"),
                    item != null ? GearInfo.Color(item) : available ? Tone.Teal : Tone.Dim,
                    item != null || available ? null : occupied ? "Занято двуручным оружием." : "Слот свободен.");
            }).ToArray();
            selected = Menu.Choose(new Page("Снаряжение", options, i =>
            {
                var slot = slots[i];
                var info = gear.TryGetValue(slot, out var item) ? GearInfo.Describe(item) : new Panel();
                if (matches[slot].Count > 0)
                    info.Title($"Enter — подобрать из сумки ({matches[slot].Count})" + (item != null ? " или снять" : ""));
                else if (item != null)
                    info.Title("Enter — снять в сумку");
                else
                    info.Hint("В сумке нет подходящих вещей.");
                if (item == null) return info;
                info.Space();
                info.Hint("Если снять эту вещь");
                var rest = gear.Where(p => p.Key != slot).Select(p => p.Value);
                GearInfo.Changes(info, Hero, rest);
                return info;
            })
            {
                Header = Labels.Overview(Hero),
                Aside = i => gear.TryGetValue(slots[i], out var worn) ? Illustrations.Gear(worn) : Illustrations.Hero(Hero.Class)
            }, selected);
            if (selected < 0) return;
            var chosen = slots[selected];
            if (matches[chosen].Count == 0) session.Play(new Decision.Unequip(chosen));
            else FitSlot(chosen, matches[chosen]);
        }
    }

    private void FitSlot(Slot slot, IReadOnlyList<GearSelection> matches)
    {
        var choices = matches.Select(m =>
            new Option(m.Item.Name, $"ур. {m.Item.Level}", GearInfo.Color(m.Item))).ToList();
        if (Inventory.Equipped.ContainsKey(slot)) choices.Add(new("Снять в сумку", Color: Tone.Red));
        int index = Menu.Choose(new Page($"Примерка · {Labels.SlotName(slot)}", choices, i =>
        {
            if (i < matches.Count)
            {
                var info = GearInfo.Compare(Hero, matches[i].Item, slot);
                info.Hint("Enter — надеть. Снятые вещи вернутся в сумку.");
                return info;
            }
            var current = GearInfo.Describe(Inventory.Equipped[slot]);
            GearInfo.Changes(current, Hero, Inventory.Equipped.Where(p => p.Key != slot).Select(p => p.Value));
            return current;
        })
        {
            Header = Labels.Overview(Hero),
            Aside = i => Illustrations.Gear(i < matches.Count ? matches[i].Item : Inventory.Equipped[slot])
        });
        if (index < 0) return;
        if (index == matches.Count) session.Play(new Decision.Unequip(slot));
        else if (matches[index].Verify(session)) session.Play(new Decision.Equip(matches[index].Index, slot));
    }
}

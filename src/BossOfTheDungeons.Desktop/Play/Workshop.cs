using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Crafting;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Trading;
using BossOfTheDungeons.Presentation.Workshop;

namespace BossOfTheDungeons.Desktop.Play;

internal static class Workshop
{
    internal static string? Price(int available, int cost, string unit = "золота") =>
        available < cost ? $"Не хватает {cost - available} {unit}." : null;

    internal static string Position(Slot slot) => slot switch
    {
        Slot.Ring1 => "Первое кольцо",
        Slot.Ring2 => "Второе кольцо",
        Slot.Weapon1 => "Правая рука",
        Slot.Weapon2 => "Левая рука",
        Slot.Helmet => "Шлем",
        Slot.Gloves => "Перчатки",
        Slot.Boots => "Сапоги",
        Slot.Armor => "Доспех",
        Slot.Belt => "Пояс",
        Slot.Amulet => "Амулет",
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    private static string Property(Modifier value)
    {
        string tier = value.Tier switch { Modifier.ExceptionalTier => "Особое · ", > 0 => $"T{value.Tier} · ", _ => "" };
        return $"{tier}{value}" + (value.Bound ? " (закреплено)" : "");
    }

    internal static string ItemInfo(Item item)
    {
        string rarity = item.Rarity switch
        {
            ItemRate.Common => "Обычное",
            ItemRate.Magical => "Магическое",
            ItemRate.Rare => "Редкое",
            ItemRate.Legendary => "Реликвия",
            ItemRate.Unique => "Уникальное",
            _ => throw new ArgumentOutOfRangeException(nameof(item))
        };
        string modifiers = string.Join(", ", item.Affixes.Prepend(item.Base).Select(Property));
        string sigil = item.Sigil != Sigil.None ? $" · Руна «{Sigils.Describe(item.Sigil).Name}»" : "";
        string path = item.RequiredPath == Ascendancy.None ? "" : $" Для «{Talents.Describe(item.RequiredPath).Name}».";
        string forge = item.TemperedAffix is int index ? $" Закалка №{index + 1}. Кузня закрыта навсегда." :
            item.Refined ? " Тип урона уже выбран." : "";
        return $"{rarity} · Ур. {item.Level} · {modifiers}{sigil}.{path}{forge} {item.Effect}".TrimEnd();
    }

    private static Choice TrySlots(Character hero, Item item, Func<Slot, Choice> show, Slot? initial = null)
    {
        var slots = Inventory.Slots(item);
        string hint = item.Type == ItemTypeEnum.Ring ? "Другая ячейка кольца" : "Сменить руку";
        return Choice.Cycle(slots, Array.IndexOf(slots, initial ?? hero.Inventory.PreferredSlot(item)), hint, show);
    }

    private static string Comparison(HeroStats before, HeroStats after)
    {
        List<string> changes = [];
        void Compare(string name, int old, int next)
        {
            if (old != next) changes.Add($"{name} {old} → {next}");
        }
        Compare("Здоровье", before.Life, after.Life);
        Compare("Барьер", before.Barrier, after.Barrier);
        Compare("Броня", before.Defense.Armor, after.Defense.Armor);
        Compare("Мана", before.Mana, after.Mana);
        Compare("Сила умений", before.Power, after.Power);
        Compare("Крит", before.CriticalChance, after.CriticalChance);
        Compare("Удары", before.HitBonus, after.HitBonus);
        Compare("Состояния", before.DotBonus, after.DotBonus);
        Compare("Магия", before.Defense.Magic, after.Defense.Magic);
        Compare("Хаос", before.Defense.Chaos, after.Defense.Chaos);
        Compare("Сила", before.Strength, after.Strength);
        Compare("Ловкость", before.Dexterity, after.Dexterity);
        Compare("Интеллект", before.Intelligence, after.Intelligence);
        if (before.Initiative != after.Initiative)
            changes.Add($"Инициатива {before.Initiative:0.##} → {after.Initiative:0.##}");
        return changes.Count == 0 ? "" : string.Join(" · ", changes) + ". ";
    }

    internal static string Fit(Character hero, Item item, Slot slot)
    {
        var bag = hero.Inventory;
        var after = HeroStats.Calculate(hero, bag.Preview(item, slot));
        var removed = bag.Displaced(item, slot).Where(bag.Equipped.ContainsKey).Select(s => bag.Equipped[s].Name);
        return $"{Position(slot)} · {string.Join(", ", removed.DefaultIfEmpty("свободно"))}. " +
            $"{Comparison(hero.Stats(), after)}{ItemInfo(item)}";
    }

    public static Sheet Gear(Character hero) => new(Screen.Gear, "Снаряжение",
        hero.Inventory.Bag.Select((item, index) => TrySlots(hero, item, slot =>
            new Choice(item.Name, Fit(hero, item, slot), Order: new Decision.Equip(index, slot))
            { Fitting = new(hero, item, slot, "Перетащите вещь на героя или в ячейку") })).ToArray());

    public static Sheet Equipped(Character hero) => new(Screen.Hero, "Снять вещь",
        hero.Inventory.Equipped.OrderBy(pair => pair.Key).Select(pair =>
        {
            var after = HeroStats.Calculate(hero, hero.Inventory.Equipped.Where(other => other.Key != pair.Key).Select(p => p.Value));
            return new Choice($"Снять · {pair.Value.Name}", $"{Position(pair.Key)}. {Comparison(hero.Stats(), after)}{ItemInfo(pair.Value)}",
                Order: new Decision.Unequip(pair.Key));
        }).ToArray());

    public static Sheet ShopFor(Campaign run)
    {
        var hero = run.Hero;
        var goods = run.Shop.Products.Select((item, i) => TrySlots(hero, item, slot =>
            new Choice($"{item.Name} · {item.Price} з.", Fit(hero, item, slot), Price(hero.Gold, item.Price), new Decision.Buy(i))
            { Fitting = new(hero, item, slot, $"В сумку · Цена {item.Price} золота · В наличии {hero.Gold}") }));
        string? empty = hero.Inventory.Bag.Count == 0 ? "Сумка пуста." : null;
        return new(Screen.Shop, "Лавка", [
            new("Книги умений", $"Изучить новое умение за {Shop.SkillPrice} золота. Настройте набор в разделе «Умения».",
                Open: () => new(Screen.Shop, "Книги умений", Skill.OrdinaryFor(hero).Select(skill =>
                    new Choice(Skill.Get(skill).Name, $"{Shop.SkillPrice} золота. {Skill.Get(skill).Description}",
                        hero.Knows(skill) ? "Уже изучено." : Price(hero.Gold, Shop.SkillPrice), new Decision.BuySkill(skill))).ToArray())),
            new("Молитвы", "Используйте снаряжённую молитву при входе в зал. Запас лавки пополняется при возвращении.",
                run.Rules.HasGoal ? "Недоступно в этом режиме." : run.Depth < Prayers.UnlockDepth ? "Победите Ключника." : null,
                Open: () => PrayerShop(run)),
            new("Продать", "Обменять вещь из сумки на золото.", empty, Open: () => Trade(hero, false)),
            new("Разобрать", "Уничтожить вещь из сумки и получить осколки.", empty, Open: () => Trade(hero, true)),
            .. goods
        ]);
    }

    private static Sheet Trade(Character hero, bool salvage) =>
        new(Screen.Shop, salvage ? "Разобрать" : "Продать", hero.Inventory.Bag.Select((item, index) =>
        {
            string price = salvage ? $"Осколки +{item.Salvage}" : $"Золото +{item.SellPrice}";
            string question = $"{(salvage ? "Разобрать" : "Продать")} «{item.Name}»? {price}. Вернуть вещь нельзя.";
            return new Choice($"{item.Name} · {price}", ItemInfo(item), Order: new Decision.Trade(index, salvage),
                Confirmation: question);
        }).ToArray());

    private static Sheet PrayerShop(Campaign run) =>
        new(Screen.Shop, "Молитвы", Prayers.All.Select(prayer =>
        {
            int cost = Prayers.Price(prayer);
            return new Choice($"{Prayers.Name(prayer)} · {cost} з.", $"В запасе {run.Hero.Count(prayer)}. {Prayers.Description(prayer)}",
                !run.Shop.Available(prayer) ? "Запас лавки исчерпан." : Price(run.Hero.Gold, cost), new Decision.BuyPrayer(prayer));
        }).ToArray());

    public static Sheet Forge(Campaign run) => new(Screen.Forge, "Кузня", run.Hero.Inventory.Bag.Select((item, index) =>
        TrySlots(run.Hero, item, slot => new Choice(item.Name, ItemInfo(item), item.Sealed ? "Вещь запечатана." : null,
            Open: () => Techniques(run, item, index, slot))
        { Fitting = new(run.Hero, item, slot, $"До ковки · Осколки {run.Hero.Shards}") })).ToArray());

    private static Sheet Techniques(Campaign run, Item item, int index, Slot initial)
    {
        var hero = run.Hero;
        string? Cost(int cost) => Price(hero.Shards, cost, "осколков");
        var rows = new List<Choice>
        {
            new("Улучшить", $"Добавить случайное свойство за {item.UpgradeCost} оск. {ItemInfo(item)}",
                !item.CanUpgrade ? "Для свойств нет места." : Cost(item.UpgradeCost), new Decision.Forge(index),
                Confirmation: $"Потратить {item.UpgradeCost} оск. на «{item.Name}»? Новое свойство определяется случайно."),
            new("Перенести свойство", $"Перенос стоит {TransferPlan.Cost} оск. Донор исчезнет. Закреплённое свойство нельзя перековать.",
                item.HasImprint ? "На вещи уже есть отпечаток." : hero.Inventory.Bag.Count < 2 ? "Нужна вторая вещь." : null,
                Open: () => Transfers(hero, item, index, initial)),
            new("Начертать руну", $"Руна заменит прежнюю. Цена {Sigils.Cost} оск.",
                run.Cleared < Sigils.UnlockFloor ? $"Победите на этаже {Sigils.UnlockFloor}." :
                !Sigils.Accepts(item) ? "Нужны пояс, кольцо или амулет." : null, Open: () => Runes(hero, item, index, initial))
        };
        foreach (var (position, affix) in item.Affixes.Index())
        {
            var detail = $"Заменить «{affix}» случайным свойством за {ItemGenerator.ReforgeCost} оск.?";
            rows.Add(new($"Перековать · {affix}", detail, affix.Bound ? "Свойство закреплено." : Cost(ItemGenerator.ReforgeCost),
                new Decision.Forge(index, position), Confirmation: detail));
            foreach (var type in Essence.All.Select(e => (DamageType?)e.Type).Append(null))
                if (EssencePlan.Create(item, position, type) is { } plan)
                {
                    string name = plan.Temper ? "Закалка" : $"Замена · {plan.Material.Name}";
                    rows.Add(new($"{position + 1}. {name}", $"Вместо «{affix}». {CostInfo(hero, plan)} Рассмотрите все исходы.",
                        Open: () => Outcomes(hero, index, plan, initial)));
                }
        }
        return new(Screen.Forge, item.Name, rows);
    }

    private static Sheet Transfers(Character hero, Item target, int index, Slot initial)
    {
        var options = hero.Inventory.Bag.SelectMany((donor, i) => i == index ? [] :
            TransferPlan.Options(target, donor).Select(plan => TrySlots(hero, target, slot =>
            {
                var old = plan.Replace is int j ? $"Вместо «{target.Affixes[j]}»." : "Дополнительное свойство.";
                string question = $"Уничтожить донора «{donor.Name}» и потратить {TransferPlan.Cost} оск.? {old}";
                return new Choice($"{donor.Name} · {donor.Affixes[plan.Source]}", $"{old} {Fit(hero, plan.Result, slot)}",
                    Price(hero.Shards, TransferPlan.Cost, "осколков"), new Decision.Transfer(index, i, plan.Source, plan.Replace),
                    Confirmation: question)
                { Fitting = new(hero, plan.Result, slot, $"{old} Донор исчезнет · {TransferPlan.Cost} оск.", target) };
            }, initial)));
        return new(Screen.Forge, "Донор", options.DefaultIfEmpty(new("Назад", "Подходящих свойств нет.")).ToArray());
    }

    private static Sheet Runes(Character hero, Item item, int index, Slot initial) => new(Screen.Forge, "Руны", Sigils.All.Select(id =>
    {
        var (name, condition, bonus) = Sigils.Describe(id);
        return TrySlots(hero, item, slot =>
        {
            var stats = HeroStats.Calculate(hero, hero.Inventory.Preview(item with { Sigil = id }, slot));
            string state = stats.Has(id) ? "Активна" : "Неактивна";
            return new Choice(name, $"{Position(slot)} · {state}. {condition}. {bonus}",
                item.Sigil == id ? "Уже начертана." : Price(hero.Shards, Sigils.Cost, "осколков"),
                new Decision.Inscribe(index, id), Confirmation: $"Нанести руну «{name}» за {Sigils.Cost} оск.? Прежняя руна исчезнет.")
            { Fitting = new(hero, item with { Sigil = id }, slot, $"{item.Name} · Осколки {hero.Shards}/{Sigils.Cost}", item) };
        }, initial);
    }).ToArray());

    private static string CostInfo(Character hero, EssencePlan plan) =>
        $"Осколки {hero.Shards}/{plan.Shards} · {plan.Material.Name} {hero.EssenceCount(plan.Material.Type)}/{plan.Units}.";

    private static Sheet Outcomes(Character hero, int index, EssencePlan plan, Slot initial)
    {
        var title = plan.Temper ? "Закалка" : "Замена свойства";
        var warning = plan.Temper ? "Вещь будет запечатана, даже если свойство ухудшится." :
            "Повторная направленная замена будет недоступна.";
        var chance = string.Join(" · ", plan.Bands.Select((band, i) =>
            $"{band.Chance}% → {Property(plan.Preview(i, false).Affixes[plan.Affix])}"));
        var rows = new List<Choice>();
        foreach (var (result, probability, boundary) in GearComparison.Outcomes(plan))
        {
            var bound = boundary.Length == 0 ? "" : $" · {boundary}";
            rows.Add(TrySlots(hero, plan.Original, slot =>
            {
                var fitting = new Fitting(hero, result, slot, CostInfo(hero, plan), plan.Original);
                var sets = string.Join(" · ", fitting.Comparison.Sets.Select(s => $"Набор {s.Set.Number}"));
                string effect = $"{Property(plan.Original.Affixes[plan.Affix])} → {Property(result.Affixes[plan.Affix])}";
                string detail = $"{Position(slot)} · {sets} · {effect}. {fitting.Caption}";
                return new Choice($"{probability}%{bound} · {Property(result.Affixes[plan.Affix])}",
                    detail, "Примерка · исход случаен.")
                { SharedSlot = true, Fitting = fitting };
            }, initial));
        }
        rows.Add(new("Начать ковку", $"{warning} {CostInfo(hero, plan)}",
            plan.CanPay(hero) ? null : "Недостаточно материалов.", plan.Order(index),
            Confirmation: $"{warning} {CostInfo(hero, plan)} {chance}."));
        return new(Screen.Forge, title, rows);
    }
}

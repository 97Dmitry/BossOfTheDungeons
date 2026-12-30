using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal static class CampMenu
{
    public static Choice[] Choices(Campaign run)
    {
        var hero = run.Hero;
        var life = hero.Stats().Life;
        var routes = Dungeon.Routes(run.DisplayDepth).Select(route =>
        {
            var room = run.Scout(route);
            var (gold, experience, shards, heal) = Rewards.Guaranteed(room);
            string roster = string.Join(", ", room.Enemies.Select(e => e.Name));
            string hazards = string.Join(", ", room.Hazards.Select(h => Dungeon.Describe(h).Name));
            string risk = hazards.Length == 0 ? "" : $" · {hazards}";
            var node = Dungeon.Describe(route, run.DisplayDepth);
            string detail = $"{roster}{risk}. Золото +{gold} · Опыт +{experience} · Лечение {heal}%";
            if (shards > 0) detail += $" · Осколки +{shards}";
            return new Choice(node.Name, detail, Order: new Decision.Enter(route));
        });
        return
        [
            .. routes,
            new("Снаряжение", $"Вещей в сумке {hero.Inventory.Bag.Count}. Примерьте находки перед боем.",
                hero.Inventory.Bag.Count == 0 ? "Сумка пуста." : null, Next: Screen.Gear),
            new("Таланты", $"Свободных очков {hero.Points}. Изучите доступный талант.",
                hero.Points == 0 ? "Нет свободных очков." : null, Next: Screen.Talents),
            new("Отдых", $"Восстановить до половины запаса здоровья за {run.RestPrice} золота.",
                hero.LifeAt(life) == life ? "Здоровье уже полное." : hero.Gold < run.RestPrice ? "Недостаточно золота." : null,
                new Decision.Rest())
        ];
    }

    public static Choice[] TalentsFor(Character hero) => Talents.Branches
        .SelectMany(branch => branch.Nodes
            .Where(id => Talents.CanReach(id, hero.Learned))
            .Select(id =>
            {
                var node = Talents.Describe(id);
                string excludes = Talents.Rule(id).Excludes is { } other
                    ? $" Исключит «{Talents.Describe(other).Name}»." : "";
                return new Choice(node.Name, $"{branch.Name} · {node.Effect}{excludes}", Order: new Decision.Learn(id));
            })).ToArray();

    public static Choice[] Gear(Character hero, Slot[] slots)
    {
        var bag = hero.Inventory;
        var before = hero.Stats();
        return bag.Bag.Select((item, index) =>
        {
            var slot = slots[index];
            var after = HeroStats.Calculate(hero, bag.Preview(item, slot));
            var removed = bag.Displaced(item, slot).Where(bag.Equipped.ContainsKey).Select(s => bag.Equipped[s].Name);
            string location = slot switch
            {
                Slot.Ring1 => "Первое кольцо",
                Slot.Ring2 => "Второе кольцо",
                Slot.Weapon1 => "Правая рука",
                Slot.Weapon2 => "Левая рука",
                _ => item.BaseName
            };
            string detail = $"{location} · {string.Join(", ", removed.DefaultIfEmpty("свободно"))}. " +
                $"Здоровье {before.Life} → {after.Life} · Броня {before.Defense.Armor} → {after.Defense.Armor} · " +
                $"Сила умений {before.Power} → {after.Power}. {string.Join(", ", item.Affixes.Prepend(item.Base))}";
            string hint = Inventory.Slots(item).Length == 1 ? "" :
                slot is Slot.Ring1 or Slot.Ring2 ? "Другая ячейка кольца" : "Сменить руку";
            return new Choice(item.Name, detail, Order: new Decision.Equip(index, slot), Hint: hint);
        }).ToArray();
    }

    public static Choice[] RewardsFor(Character hero, Rewards reward)
    {
        var drops = reward.Drops.Select(i => i.Name).Concat(reward.Trophies.Select(s => Skill.Get(s).Name));
        string detail = $"Золото +{reward.Gold} (всего {hero.Gold}) · Опыт +{reward.Experience} · " +
            $"Осколки +{reward.Shards}. {string.Join(", ", drops)}";
        return [new("Продолжить", detail)];
    }
}

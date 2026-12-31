using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class RescueComparisonTests(ITestOutputHelper output)
{
    private const int Samples = 100_000;

    [Fact]
    public void OneIndependentRescueRollPerEligiblePositionAndShop()
    {
        void Measure(string name, Func<RunRandom, Rescue?> roll, int sparks, int seals)
        {
            int foundSparks = 0, foundSeals = 0;
            for (int seed = 0; seed < Samples; seed++)
            {
                var item = roll(new RunRandom(seed).ForSeat(0));
                if (item == Rescue.Spark) foundSparks++;
                if (item == Rescue.Seal) foundSeals++;
            }
            output.WriteLine($"{name} · {foundSparks} / {foundSeals} / {Samples - foundSparks - foundSeals}");
            Assert.InRange(Math.Abs(foundSparks - sparks), 0, 5 * Math.Sqrt(sparks));
            Assert.InRange(Math.Abs(foundSeals - seals), 0, 5 * Math.Sqrt(seals));
        }

        Measure("Лавка", r => Rescues.ShopOffer(r.For(StreamId.RescueShop, 4)), 6000, 1500);
        Measure("Убежище", r => Rescues.ShopOffer(r.For(StreamId.AtlasRescueShop, 0, 3)), 6000, 1500);
        var hunter = new Dungeon(5, Route.Altar, [], [Foe(EnemyKind.Bran)]);
        var gate = new Dungeon(4, Route.Boss, [], [Foe(EnemyKind.Keeper)]);
        var ruler = new Dungeon(27, Route.Boss, [], [Foe(EnemyKind.Smelter)])
        {
            Visit = new Crossing(District.Foundry, 1, 3, true, 0, Rewards.Empty)
        };
        Rescue? Drop(RunRandom r, Dungeon room)
        {
            var items = Rescues.Include(r, room, Rewards.Empty).RescueItems;
            return items.IsEmpty ? null : Assert.Single(items);
        }
        Measure("Охотник", r => Drop(r, hunter), 500, 100);
        Measure("Хранитель", r => Drop(r, gate), 1000, 250);
        Measure("Правитель", r => Drop(r, ruler), 2000, 500);
        var middle = ruler with { Visit = ruler.Visit with { Trial = true } };
        Measure("До финала", r => Drop(r, middle), 0, 0);
        var ordinary = hunter with { Enemies = [Foe(EnemyKind.Hound, trait: Trait.Vampiric)] };
        Measure("Обычный", r => Drop(r, ordinary), 0, 0);
    }

    [Fact]
    public void FourSealsHalveFullyEquippedAttributesForEveryClass()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var hero = Character.Create("Вернувшийся", kind);
            hero.GainExperience(10_000);
            void Wear(ItemTypeEnum type, ItemPropertyType stat)
            {
                var item = new Item(type, null, 20, ItemRate.Magical, [new(stat, 5, 1)]);
                hero.Inventory.Backpack.Add(item);
                Assert.True(hero.Inventory.Equip(0, hero.Inventory.PreferredSlot(item)));
            }
            Wear(ItemTypeEnum.Helmet, ItemPropertyType.Strength);
            Wear(ItemTypeEnum.Armor, ItemPropertyType.Strength);
            Wear(ItemTypeEnum.Belt, ItemPropertyType.Dexterity);
            Wear(ItemTypeEnum.Boots, ItemPropertyType.Dexterity);
            Wear(ItemTypeEnum.Ring, ItemPropertyType.Intelligence);
            Wear(ItemTypeEnum.Amulet, ItemPropertyType.Intelligence);
            var original = hero.Stats();
            List<string> measurements = [];
            for (int count = 0; count <= 4; count++)
            {
                var stats = hero.Stats();
                Assert.Equal(count, hero.Resurrections);
                if (count == 4)
                {
                    // The penalty stops at half of each equipped attribute, rounded up.
                    Assert.Equal((original.Strength + 1) / 2, stats.Strength);
                    Assert.Equal((original.Dexterity + 1) / 2, stats.Dexterity);
                    Assert.Equal((original.Intelligence + 1) / 2, stats.Intelligence);
                }
                var plan = SkillPlan.Build(hero, stats, SkillId.Basic);
                if (count != 3) measurements.Add($"{plan.Hit}/{stats.Life + stats.Barrier}/{stats.Mana}");
                hero.EndFight(0, 0, 0);
                hero.Resurrect();
            }
            output.WriteLine($"{hero.Profile.Name} · {string.Join(" · ", measurements)}");
        }
    }
}

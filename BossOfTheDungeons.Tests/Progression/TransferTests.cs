namespace BossOfTheDungeons.Tests.Progression;

public sealed class TransferTests
{
    private static readonly Item Donor = new(ItemTypeEnum.Amulet, null, 15, ItemRate.Magical,
        [new(ItemPropertyType.Life, 33, 1), new(ItemPropertyType.Focus, 1, 4)]);
    private static readonly Item Target = new(ItemTypeEnum.Ring, null, 15, ItemRate.Magical,
        [new(ItemPropertyType.Power, 4, 2), new(ItemPropertyType.Dexterity, 4, 2)]);

    [Fact]
    public void OnePropertyCanBeAddedOrReplaceOnlyItsOwnFamily()
    {
        var plans = TransferPlan.Options(Target, Donor).ToArray();
        Assert.Equal(4, plans.Length);
        foreach (var plan in plans)
        {
            var moved = Assert.Single(plan.Result.Affixes, m => m.Bound);
            Assert.Equal(Donor.Affixes[plan.Source], moved with { Bound = false });
            if (plan.Replace is int slot)
            {
                Assert.Equal(Target.Affixes[slot].IsPrefix, moved.IsPrefix);
                Assert.Equal(Target.Rarity, plan.Result.Rarity);
            }
            else
            {
                Assert.Equal(ItemRate.Rare, plan.Result.Rarity);
                Assert.Equal(3, plan.Result.Affixes.Length);
            }
            Assert.Empty(TransferPlan.Options(plan.Result, Donor));
            Assert.DoesNotContain(TransferPlan.Options(Target, plan.Result), p => p.Result.Affixes.Contains(moved));
        }
        Assert.False(Target.HasImprint);
        Assert.False(Donor.HasImprint);
    }

    [Fact]
    public void TierLimitDuplicateRulesAndSealedRelicsApplyBeforeAnyPayment()
    {
        var low = Target with { Level = 14 };
        Assert.DoesNotContain(TransferPlan.Options(low, Donor), p => p.Source == 0);
        var weakLife = Target with { Affixes = [new(ItemPropertyType.Life, 18, 3)] };
        Assert.Equal(0, Assert.Single(TransferPlan.Options(weakLife, Donor), p => p.Source == 0).Replace);
        var strongLife = Target with { Affixes = [new(ItemPropertyType.Life, 35, 1)] };
        Assert.DoesNotContain(TransferPlan.Options(strongLife, Donor), p => p.Source == 0);
        var relic = Donor with { Relic = Relic.Rod, Rarity = ItemRate.Legendary };
        Assert.Empty(TransferPlan.Options(Target, relic));
        Assert.Empty(TransferPlan.Options(relic, Target));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void OnlyConfirmedValidTransfersRemoveTheCorrectDonorAndBindPermanently(int index, int donor)
    {
        var run = Campaign.Start("Медь", CharacterClassEnum.Warrior, 31);
        var hero = run.Hero;
        var bag = hero.Inventory.Backpack;
        bag[0] = index == 0 ? Target : Donor;
        bag.Add(index == 1 ? Target : Donor);
        var action = new Decision.Transfer(index, donor, 0, null);
        int shards = hero.Shards = TransferPlan.Cost - 1;
        Assert.False(run.Play(action));
        Assert.Equal(shards, hero.Shards);
        hero.Shards++;
        Assert.False(run.Play(action with { Donor = index }));
        Assert.False(run.Play(action with { Donor = -1 }));
        Assert.False(run.Play(action with { Index = 2 }));
        Assert.False(run.Play(action with { Source = 2 }));
        Assert.False(run.Play(action with { Replace = 1 }));
        Assert.Equal(TransferPlan.Cost, hero.Shards);
        Assert.Empty(run.History);
        Assert.Same(Donor, bag[donor]);
        Assert.Same(Target, bag[index]);
        Assert.True(run.Play(action));
        Assert.Equal(action, Assert.Single(run.History));
        Assert.Equal(0, hero.Shards);
        Assert.Equal(1, run.Crafts);
        var result = Assert.Single(bag);
        Assert.Equal(Target.Type, result.Type);
        Assert.Equal(Donor.Affixes[0] with { Bound = true }, result.Affixes[^1]);
        hero.Shards = 12;
        Assert.False(run.Play(new Decision.Forge(0, 2)));
        Assert.True(run.Play(new Decision.Forge(0, 0)));
        Assert.True(run.Play(new Decision.Forge(0)));
        Assert.Equal(result.Affixes[2], bag[0].Affixes[2]);
        Assert.Equal(2, bag[0].Affixes.Count(m => m.IsPrefix));
        Assert.Equal(2, bag[0].Affixes.Count(m => !m.IsPrefix));
    }
}

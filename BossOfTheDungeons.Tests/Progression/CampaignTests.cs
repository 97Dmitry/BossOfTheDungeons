using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class CampaignTests
{
    [Fact]
    public void RejectedDecisionsNeverSpendResourcesOrAdvanceHistory()
    {
        var run = Campaign.Start("Тень", CharacterClassEnum.Shadow, -92);
        var offered = run.Shop.Products.ToArray();
        var item = Assert.Single(run.Hero.Inventory.Bag);
        Decision[] invalid =
        [
            new Decision.Act(Command.Guard), new Decision.EnterEcho(), new Decision.Enter(Route.Boss),
            new Decision.Learn(Talent.Meteor), new Decision.Specialize(Ascendancy.Raider),
            new Decision.Rest(), new Decision.Refund(), new Decision.Trade(1, false), new Decision.Buy(-1),
            new Decision.SetSkill(0, SkillId.Plague), new Decision.Link(Support.Echo, SkillId.DoubleStrike),
            new Decision.Forge(0, item.Affixes.Length), new Decision.Forge(-1),
            new Decision.Equip(0, (Slot)99), new Decision.Unequip(Slot.Amulet)
        ];
        Assert.All(invalid, decision => Assert.False(run.Play(decision)));
        Assert.Empty(run.History);
        Assert.Equal(32, run.Hero.Gold);
        Assert.Equal(3, run.Hero.Shards);
        Assert.Equal(0, run.Crafts);
        Assert.Equal(offered, run.Shop.Products);
        Assert.Same(item, Assert.Single(run.Hero.Inventory.Bag));

        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var active = run.Battle;
        Assert.False(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, 2))));
        Assert.False(run.Play(new Decision.Buy(0)));
        Assert.False(run.Play(new Decision.Learn(Talent.Vigor)));
        Assert.False(run.Play(new Decision.Enter(Route.Treasury)));
        Assert.Same(active, run.Battle);
        Assert.Single(run.History);
        Assert.Equal(0, run.Turns);
    }

    [Fact]
    public void VictoryTransfersEveryDropGoldAndExperienceExactlyOnce()
    {
        var run = Campaign.Start("Воин", CharacterClassEnum.Warrior, 37);
        var hero = run.Hero;
        int gold = hero.Gold, expectedXp = hero.NextLevel;
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        while (run.Battle is { } battle)
        {
            var id = battle.Mana >= 2 ? SkillId.SteelStrike : SkillId.Basic;
            Assert.True(run.Play(new Decision.Act(Command.Attack(id))));
        }
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(1, run.Kills);
        Assert.Equal(1, run.Cleared);
        var rewards = run.LastRewards!;
        Assert.Equal(gold + rewards.Gold, hero.Gold);
        Assert.Equal(2, hero.Level);
        Assert.Equal(rewards.Experience - expectedXp, hero.Experience);
        Assert.Equal(2, rewards.Drops.Length);
        Assert.Equal(rewards.Drops, hero.Inventory.Bag.Skip(1));
        Assert.False(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        Assert.Equal(3, hero.Inventory.Bag.Count);
        Assert.Equal(gold + rewards.Gold, hero.Gold);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.Null(run.LastTurn);
        Assert.Null(run.LastRewards);
    }

    [Fact]
    public void BossesAwardRelicsAndCampaignCrownRequiresExplicitOptInToEcho()
    {
        var played = new Expedition(CharacterClassEnum.Warrior, 0, Strategy.Tactical).Play();
        var run = played.Restart();
        foreach (var decision in played.History)
        {
            Assert.True(run.Play(decision));
            if (decision is not Decision.Act || run.LastRewards == null || run.Cleared % Dungeon.BossInterval != 0)
                continue;
            Assert.Equal(run.Hero.Stats().Life, run.Hero.Health);
            Assert.Equal(Character.MaxFlasks, run.Hero.Flasks);
            Assert.Equal(ItemRate.Legendary, run.LastRewards.Drops[0].Rarity);
            Assert.Equal(ItemRate.Rare, run.LastRewards.Drops[1].Rarity);
            Assert.Equal(Math.Min(3, run.Cleared / Dungeon.BossInterval) * Dungeon.SealPenalty, run.Hero.ResistancePenalty);
            if (run.State == CampaignState.Crowned) break;
        }
        Assert.Equal(CampaignState.Crowned, run.State);
        Assert.Equal(Dungeon.CampaignDepth, run.DisplayDepth);
        Assert.False(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(run.Play(new Decision.EnterEcho()));
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(Dungeon.CampaignDepth + 1, run.Depth);
        Assert.False(run.Play(new Decision.EnterEcho()));
        Assert.Single(run.Scout(Route.Shelter).Hazards);
    }

    [Fact]
    public void ScoutDoesNotRerollEncountersOrShareMutableState()
    {
        var run = Campaign.Start("Разведчик", CharacterClassEnum.Shadow, int.MaxValue);
        var first = run.Scout(Route.Altar);
        run.Scout(Route.Treasury);
        run.Scout(Route.Shelter);
        Assert.Empty(run.History);
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        var actual = run.Battle!.Room;
        Assert.NotSame(first.Enemies[0], actual.Enemies[0]);
        Assert.Equal(first.Hazards, actual.Hazards);
        Assert.Equal(first.Enemies[0].Kind, actual.Enemies[0].Kind);
        Assert.Equal(first.Enemies[0].Trait, actual.Enemies[0].Trait);
        Assert.Equal(first.Enemies[0].Health, actual.Enemies[0].Health);
    }

    [Fact]
    public void RoutesHaveDistinctHazardsAndLegalEnemyCombinationsAtEveryDepth()
    {
        var random = new RunRandom(5);
        for (int depth = 1; depth <= Dungeon.FinalDepth; depth++)
        {
            var routes = Dungeon.Routes(depth);
            bool boss = depth % Dungeon.BossInterval == 0;
            Assert.Equal(boss ? 1 : 3, routes.Length);
            foreach (var route in routes)
            {
                var room = Dungeon.Generate(random, depth, route);
                int extra = depth > Dungeon.CampaignDepth ? 1 : 0;
                int threats = route switch { Route.Altar => 2, Route.Treasury => 1, _ => 0 };
                Assert.Equal(threats + extra, room.Hazards.Count);
                Assert.Distinct(room.Hazards);
                Assert.Distinct(room.Enemies.Select(e => e.Kind));
                Assert.InRange(room.Enemies.Count, 1, 3);
                Assert.All(room.Enemies, enemy => Assert.Equal(boss, enemy.Boss));
                if (boss) Assert.Equal(1 + extra, room.Enemies.Count);
                if (room.Hunt is { } hunt)
                {
                    Assert.Equal(Route.Altar, route);
                    Assert.Equal((hunt.Kind, hunt.Catalyst, Trait.None),
                        (room.Enemies[0].Kind, room.Enemies[0].Catalyst, room.Enemies[0].Trait));
                }
                else if (route == Route.Altar) Assert.NotEqual(Trait.None, room.Enemies[0].Trait);
            }
        }
    }

    [Fact]
    public void RandomSequenceIsStableAcrossRuntimeUpdates()
    {
        var dice = new Dice(0);
        int[] expected = [43065, 40554, 23832, 47272, 35178, 40716];
        Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(_ => dice.Next(65536)));
    }
}

namespace BossOfTheDungeons.Tests.Progression;

public sealed class CharacterTests
{
    [Fact]
    public void StartingOrRestartingACampaignKeepsTheHerosInitiativeOnEntry()
    {
        var hero = Character.Create("Тур", CharacterClassEnum.Warrior);
        var run = Campaign.Start("Тур", CharacterClassEnum.Warrior, 37);
        var replay = run.Restart();
        var battle = Battle.Begin(hero, run.Scout(Route.Shelter));
        Assert.Equal(hero.Stats().Initiative, battle.HeroInitiative);
        foreach (var campaign in new[] { run, replay })
        {
            Assert.True(campaign.Play(new Decision.Enter(Route.Shelter)));
            Assert.Equal(battle.HeroInitiative, campaign.Battle!.HeroInitiative);
            Assert.True(campaign.Battle.HeroReadiness >= Initiative.Threshold);
        }
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, SkillId.SteelStrike, 100, 10, 4, 1)]
    [InlineData(CharacterClassEnum.Shadow, SkillId.DoubleStrike, 75, 4, 10, 2)]
    [InlineData(CharacterClassEnum.Mage, SkillId.FireBall, 50, 2, 2, 12)]
    public void NewHeroesReceiveTheirClassStatsSignatureSkillAndStartingGear(CharacterClassEnum kind, SkillId signature, int life,
        int strength, int dexterity, int intelligence)
    {
        var hero = Campaign.Start("Тур", kind, 31).Hero;
        var stats = hero.Stats();
        Assert.Equal((life, strength, dexterity, intelligence),
            (stats.Life, stats.Strength, stats.Dexterity, stats.Intelligence));
        Assert.Equal(signature, hero.Skills[0]);
        Assert.Equal(signature, hero.Links[Support.Thrift]);
        Assert.Equal(ItemRate.Magical, Assert.Single(hero.Inventory.Bag).Rarity);
        Assert.Equal(WeaponItemTypeEnum.OneHanded, hero.Inventory.Equipped[Slot.Weapon1].Weapon);
    }

    [Fact]
    public void SpareExperienceCarriesAcrossMultipleLevelsAndStopsAtCap()
    {
        var hero = Character.Create("Роса", CharacterClassEnum.Mage);
        hero.GainExperience(48 + 56 + 64 + 71);
        Assert.Equal(4, hero.Level);
        Assert.Equal(71, hero.Experience);
        Assert.Equal(2, hero.LinkSlots);
        Assert.Equal(2, hero.SkillSlots);
        hero.GainExperience(1);
        Assert.Equal(3, hero.SkillSlots);
        hero.GainExperience(10_000);
        Assert.Equal(Character.LevelCap, hero.Level);
        Assert.Equal(Character.LevelCap, hero.Points);
        Assert.Equal(0, hero.Experience);
        Assert.Throws<ArgumentOutOfRangeException>(() => hero.GainExperience(-1));
    }

    [Fact]
    public void ASecondTalentRequiresTheFirstFromItsOwnGroup()
    {
        var hero = Character.Create("Лёд", CharacterClassEnum.Shadow);
        Assert.False(hero.Learn(Talent.Alchemy));
        Assert.True(hero.Learn(Talent.Vigor));
        Assert.False(hero.Learn(Talent.Plates));
        hero.GainExperience(200);
        Assert.False(hero.Learn(Talent.Vigor));
        Assert.True(hero.Learn(Talent.Plates));
        Assert.False(hero.Learn(Talent.Precision));
        Assert.False(hero.Learn(Talent.Alchemy));
        Assert.True(hero.Learn(Talent.Blood));
        Assert.True(hero.Learn(Talent.Alchemy));
        Assert.Equal(0, hero.Points);
        int after = hero.Gold - hero.RefundCost;
        Assert.True(hero.Refund());
        Assert.Equal(after, hero.Gold);
        Assert.Equal(hero.Level, hero.Points);
        Assert.False(hero.Refund());
        Assert.False(hero.Learn(Talent.Harvest));
    }

    [Fact]
    public void PathHintsUseTheNearestEntranceAndRespectBothForks()
    {
        var learned = new HashSet<Talent>();
        foreach (var goal in Enum.GetValues<Talent>())
        {
            var path = Talents.ShortestPath(goal, learned);
            Assert.Equal(goal, path[^1]);
            var simulated = new HashSet<Talent>();
            foreach (var node in path)
            {
                Assert.True(Talents.CanReach(node, simulated));
                Assert.True(simulated.Add(node));
            }
        }
        Assert.Equal([Talent.Blood, Talent.Alchemy, Talent.Harvest, Talent.Pact],
            Talents.ShortestPath(Talent.Pact, learned));
        learned.UnionWith([Talent.Vigor, Talent.Plates]);
        Assert.Equal([Talent.Blood, Talent.Alchemy, Talent.Thirst], Talents.ShortestPath(Talent.Thirst, learned));
        learned.UnionWith([Talent.Blood, Talent.Alchemy, Talent.Thirst, Talent.Transfusion]);
        Assert.Empty(Talents.ShortestPath(Talent.Harvest, learned));
        Assert.Empty(Talents.ShortestPath(Talent.Pact, learned));
        Assert.Empty(Talents.ShortestPath(Talent.Transfusion, learned));
    }

    [Fact]
    public void AscendancyIsClassLockedAndCannotBeRefunded()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var hero = Character.Create("Уголёк", kind);
                Assert.False(hero.Specialize(path, Dungeon.BossInterval - 1));
                Assert.False(hero.Specialize(Ascendancy.None, Dungeon.BossInterval));
                Assert.False(hero.Specialize(kind == CharacterClassEnum.Mage
                    ? Ascendancy.Guardian : Ascendancy.Elementalist, Dungeon.BossInterval));
                Assert.True(hero.Specialize(path, Dungeon.BossInterval));
                Assert.False(hero.Specialize(path, Dungeon.BossInterval + 1));
                Assert.True(hero.Learn(Talent.Blood));
                Assert.True(hero.Refund());
                Assert.Equal(path, hero.Path);
            }
    }

    [Fact]
    public void ExclusiveLinksMoveOnlyWhenTheDestinationAcceptsThem()
    {
        var hero = Character.Create("Лист", CharacterClassEnum.Warrior);
        Assert.False(hero.Link(Support.BloodPrice, SkillId.SteelStrike));
        Assert.True(hero.Link(Support.Fan, SkillId.SteelStrike));
        Assert.False(hero.Link(Support.Fan, SkillId.Sunder));
        Assert.False(hero.Link(Support.Rot, SkillId.SteelStrike));
        Assert.Equal(SkillId.SteelStrike, hero.Links[Support.Fan]);
        hero.GainExperience(200);
        Assert.True(hero.Link(Support.Kindling, SkillId.Sunder));
        Assert.True(hero.Link(Support.Rot, SkillId.Sunder));
        Assert.True(hero.Link(Support.Kindling, SkillId.SteelStrike));
        Assert.Empty(hero.Supports(SkillId.Sunder));
        Assert.False(hero.SetSkill(0, SkillId.Sunder));
        hero.Study(SkillId.Lance);
        Assert.True(hero.SetSkill(0, SkillId.Lance));
        Assert.Empty(hero.Links);
    }

    [Theory]
    [InlineData(Support.Rot, Support.Brutality)]
    [InlineData(Support.Kindling, Support.Brutality)]
    [InlineData(Support.BloodPrice, Support.Thrift)]
    public void ConflictingSupportsRejectEachOtherInBothLinkOrders(Support first, Support second)
    {
        const SkillId id = SkillId.SteelStrike;
        Assert.True(Skill.Compatible(first, id, [], 5));
        Assert.True(Skill.Compatible(second, id, [], 5));
        Assert.False(Skill.Compatible(first, id, [second], 5));
        Assert.False(Skill.Compatible(second, id, [first], 5));
    }

    [Fact]
    public void MutatingReturnedSupportArrayCannotChangeTheBuild()
    {
        var run = Campaign.Start("Ворон", CharacterClassEnum.Warrior, 1);
        var links = run.Hero.Supports(SkillId.SteelStrike);
        links[0] = Support.Echo;
        Assert.Equal(Support.Thrift, Assert.Single(run.Hero.Supports(SkillId.SteelStrike)));
        Assert.Throws<NotSupportedException>(() => ((IList<Item>)run.Hero.Inventory.Bag).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<Decision>)run.History).Add(new Decision.Rest()));
        Assert.Empty(run.History);
    }
}

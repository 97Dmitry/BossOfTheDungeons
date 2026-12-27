using System.Text;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ReplayTests
{
    private static Campaign Load(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return Replay.Read(stream);
    }

    private static Campaign Reload(Campaign run)
    {
        using var stream = new MemoryStream();
        Replay.Write(stream, run);
        stream.Position = 0;
        return Replay.Read(stream);
    }

    [Fact]
    public void VersionOneRecordingKeepsItsFightAndLoot()
    {
        // A recorded playthrough, independent of the current writer and simulation strategy.
        var run = Load("""
            {"Version":1,"Name":"Тарра","Class":"Mage","Seed":6557,"Actions":[
              {"action":"equip","Index":0,"Slot":"Weapon1"},
              {"action":"equip","Index":0,"Slot":"Weapon2"},
              {"action":"enter","Route":"Treasury"},
              {"action":"act","Command":{"Kind":"Attack","Skill":"FireBall","Target":0}},
              {"action":"act","Command":{"Kind":"Attack","Skill":"FireBall","Target":0}}
            ]}
            """);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(1, run.Cleared);
        var review = new BattleReview(run, 1);
        var enemy = Assert.Single(review.Opening.Enemies);
        Assert.Equal(EnemyKind.Viper, enemy.Kind);
        Assert.Equal(46, enemy.Health);
        var second = review.Turns[1];
        Assert.Equal(23, second.Before.Enemies[0].Health);
        Assert.Equal(4, second.Before.Barrier);
        Assert.True(second.Before.Wounds.Has(Status.Poison));
        Assert.Equal(4, second.Result.Next.Focus);
        Assert.Equal(54, run.Hero.Gold);
        Assert.Equal(13, run.Hero.Experience);
        Assert.Collection(run.Hero.Inventory.Bag,
            item => Assert.Equal(WeaponItemTypeEnum.TwoHanded, item.Weapon),
            item => Assert.Equal(ItemTypeEnum.Boots, item.Type),
            item =>
            {
                Assert.Equal(ItemTypeEnum.Helmet, item.Type);
                Assert.Equal(new Modifier(ItemPropertyType.Strength, 4, 4), item.Affixes[0]);
                Assert.Equal(new Modifier(ItemPropertyType.Armor, 10, 4), item.Affixes[1]);
            });
    }

    [Fact]
    public void ReloadInCombatRecreatesGearAndTheSameNextTurn()
    {
        var run = Campaign.Start("Серый Страж", CharacterClassEnum.Warrior, int.MinValue);
        Decision[] preparation =
        [
            new Decision.Learn(Talent.Might), new Decision.Refund(), new Decision.Learn(Talent.Vigor),
            new Decision.Forge(0, 0), new Decision.Trade(0, true), new Decision.Buy(0),
            new Decision.Unequip(Slot.Weapon1), new Decision.Forge(1), new Decision.Equip(1, Slot.Weapon1),
            new Decision.Unlink(Support.Thrift), new Decision.SetSkill(1, SkillId.DoubleStrike),
            new Decision.Link(Support.Rot, SkillId.DoubleStrike), new Decision.Enter(Route.Altar),
            new Decision.Act(Command.Guard)
        ];
        foreach (var decision in preparation) Assert.True(run.Play(decision), decision.ToString());
        var loaded = Reload(run);
        Assert.Equal(preparation, loaded.History);
        Assert.Equal(run.Seed, loaded.Seed);
        Assert.Equal(run.Hero.Name, loaded.Hero.Name);
        Assert.Equal(run.Hero.Stats(), loaded.Hero.Stats());
        Assert.Equal(run.Hero.Shards, loaded.Hero.Shards);
        Assert.Equal(run.Hero.Gold, loaded.Hero.Gold);
        Assert.Equal(run.Battle!.Wounds.Active, loaded.Battle!.Wounds.Active);
        Assert.True(loaded.Battle.Guarded);
        Assert.Equal(2, loaded.Crafts);
        var action = new Decision.Act(Command.Attack(SkillId.SteelStrike));
        Assert.True(run.Play(action));
        Assert.True(loaded.Play(action));
        Assert.Equal(run.LastTurn!.Events, loaded.LastTurn!.Events);
        Assert.Equal(run.LastTurn.Next.Life, loaded.LastTurn.Next.Life);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Shadow, 1)]
    [InlineData(CharacterClassEnum.Mage, 14)]
    [InlineData(CharacterClassEnum.Warrior, 5)]
    public void FullExpeditionKeepsItsResultsAndSpecialization(CharacterClassEnum heroClass, int seed)
    {
        var original = new Expedition(heroClass, seed, Strategy.Tactical).Play();
        var loaded = Reload(original);
        Assert.Equal(original.History, loaded.History);
        Assert.Equal(original.State, loaded.State);
        Assert.Equal(original.Cleared, loaded.Cleared);
        Assert.Equal(original.Kills, loaded.Kills);
        Assert.Equal(original.Turns, loaded.Turns);
        Assert.Equal(original.Hero.Path, loaded.Hero.Path);
        Assert.Equal(original.Hero.Stats(), loaded.Hero.Stats());
        Assert.Equal(original.LastTurn!.Events, loaded.LastTurn!.Events);
        Assert.False(loaded.Play(new Decision.Enter(Route.Shelter)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"Version\":1}")]
    [InlineData("""{"Version":1,"Name":null,"Class":"Mage","Seed":9,"Actions":[]}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":"Mage","Seed":9,"Actions":null}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":"Mage","Seed":9,"Actions":[null]}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":"Mage","Actions":[]}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":"Other","Seed":9,"Actions":[]}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":1,"Seed":9,"Actions":[]}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":"Mage","Seed":9,"Seed":7,"Actions":[]}""")]
    [InlineData("""{"Version":1,"Name":"\u001b[H","Class":"Mage","Seed":9,"Actions":[]}""")]
    [InlineData("""{"Version":1,"Name":"a","Class":"Mage","Seed":9,"Gold":999,"Actions":[]}""")]
    public void MalformedOrAmbiguousHeaderIsRejected(string json) =>
        Assert.Throws<InvalidDataException>(() => Load(json));

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"action":"skip"}""")]
    [InlineData("""{"action":"enter"}""")]
    [InlineData("""{"action":"enter","Route":"Boss"}""")]
    [InlineData("""{"action":"equip","Slot":"Armor","Index":-1}""")]
    [InlineData("""{"action":"specialize","Path":"Trickster"}""")]
    [InlineData("""{"action":"enter","Route":"Shelter"},{"action":"buy","Index":0}""")]
    [InlineData("""{"action":"enter","Route":"Shelter"},{"action":"act","Command":{}}""")]
    [InlineData("""{"action":"enter","Route":"Shelter"},{"action":"act","Command":{"Kind":"Guard","Skill":"Basic"}}""")]
    [InlineData("""{"action":"enter","Route":"Shelter"},{"action":"act","Command":{"Kind":"Guard","Skill":"Basic","Target":2}}""")]
    public void InvalidHistoryNeverReturnsAPartialRun(string actions)
    {
        var json = $$"""{"Version":1,"Name":"a","Class":"Mage","Seed":9,"Actions":[{{actions}}]}""";
        Assert.Throws<InvalidDataException>(() => Load(json));
    }

    [Fact]
    public void OlderOrNewerRulesDoNotReplaySilently()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            Load("""{"Version":999,"Name":"a","Class":"Warrior","Seed":0,"Actions":[]}"""));
        Assert.Contains("999", error.Message);
    }
}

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

    private static string Save(Campaign run)
    {
        using var stream = new MemoryStream();
        Replay.Write(stream, run);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void NewRunsRequireEightEvenBeforeTheFirstDecision(CharacterClassEnum kind)
    {
        var run = Campaign.Start("Сова", kind, 37);
        var initial = Save(run);
        Assert.Contains("\"Version\":8", initial);
        Assert.Contains("\"Encounters\":\"Hunts\"", initial);
        Assert.Throws<InvalidDataException>(() => Load(initial.Replace(",\"Encounters\":\"Hunts\"", "")));
        Assert.Throws<InvalidDataException>(() => Load(initial.Replace("\"Hunts\"", "null")));
        Assert.Throws<InvalidDataException>(() => Load(initial.Replace("\"Hunts\"", "\"Unknown\"")));
        if (kind >= CharacterClassEnum.ShadowMage)
            Assert.Throws<InvalidDataException>(() => Load(initial.Replace("\"Hunts\"", "\"Classic\"")));
        Assert.Throws<InvalidDataException>(() => Load(initial.Replace("\"Version\":8", "\"Version\":7")));
        Assert.Equal(kind, Load(initial).Hero.Class);
        Assert.True(run.Play(new Decision.Learn(Talents.Personal(kind)[0].Root)));
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(run.Hero.Profile.First))));
        var copy = Reload(run);
        Assert.Equal(run.State, copy.State);
        Assert.Equal(run.Hero.Stats(), copy.Hero.Stats());
        Assert.Equal(run.Hero.Skills, copy.Hero.Skills);
        Assert.Equal(run.LastTurn!.Events, copy.LastTurn!.Events);
        Assert.Equal(run.LastTurn.Next.LastTarget, copy.LastTurn.Next.LastTarget);
        Assert.Equal(run.LastTurn.Next.Charge, copy.LastTurn.Next.Charge);
        if (copy.Battle != null)
        {
            var next = Command.Attack(run.Hero.Profile.Second);
            var forecast = new Combat(run.Hero, run.Battle!, run.Seed).Preview(next);
            Assert.NotNull(forecast);
            Assert.True(copy.Play(new Decision.Act(next)));
            Assert.Equal(forecast.Events, copy.LastTurn!.Events);
        }
    }

    [Fact]
    public void FirstGuardianDropSurvivesScoutingPreviewsAFlaskAndReload()
    {
        var source = new Expedition(CharacterClassEnum.Warrior, 11, Strategy.Tactical).Play();
        var baseline = source.Restart();
        foreach (var decision in source.History)
        {
            if (baseline.Depth == 4 && decision is Decision.Enter) break;
            Assert.True(baseline.Play(decision));
        }
        var run = Reload(baseline);
        for (int i = 0; i < 3; i++)
        {
            var room = run.Scout(Route.Boss);
            var keeper = Assert.Single(room.Enemies);
            Assert.Equal(EnemyKind.Keeper, keeper.Kind);
            Assert.Contains(Ascendancy.Inquisitor, MonsterLoot.For(room, keeper)!.Value.Paths);
        }
        Assert.Equal(baseline.History, run.History);
        foreach (var copy in new[] { baseline, run })
        {
            Assert.True(copy.Play(new Decision.Enter(Route.Boss)));
            Assert.True(copy.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        }
        Assert.True(run.Play(new Decision.Act(Command.Flask)));
        run = Reload(run);
        var combat = new Combat(run.Hero, run.Battle!, run.Seed);
        foreach (var skill in run.Hero.Skills) Assert.NotNull(combat.Preview(Command.Attack(skill)));
        Assert.Null(run.LastRewards);
        AtlasCheckpoint.Finish(baseline);
        AtlasCheckpoint.Finish(run);
        var expected = Uniques.For(Ascendancy.Inquisitor);
        Assert.Same(expected, Assert.Single(baseline.LastRewards!.Drops.Skip(2)));
        foreach (var copy in new[] { run, Reload(run) })
        {
            Assert.Equal(4, copy.Cleared);
            Assert.Same(expected, Assert.Single(copy.LastRewards!.Drops.Skip(2)));
            Assert.Same(expected, copy.Hero.Inventory.Bag[^1]);
            Assert.Equal(baseline.LastRewards.Trophies.ToArray(), copy.LastRewards.Trophies.ToArray());
            Assert.Equal(baseline.LastRewards.Drops.SelectMany(i => i.Affixes),
                copy.LastRewards.Drops.SelectMany(i => i.Affixes));
        }
    }

    [Fact]
    public void EnteringAnAltarReplaysTheAnnouncedHunterPrizeAndTurnForecast()
    {
        var played = new Expedition(CharacterClassEnum.Warrior, 100, Strategy.Tactical).Play();
        var run = played.Restart();
        foreach (var decision in played.History)
        {
            if (run.Depth == 5 && decision is Decision.Enter) break;
            Assert.True(run.Play(decision));
        }
        var expected = run.Scout(Route.Altar).Hunt!;
        Assert.NotNull(expected);
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        run = Reload(run);
        Assert.Equal(expected, run.Battle!.Room.Hunt);
        while (run.Battle is { } battle)
        {
            var command = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, empower: true);
            var turn = new Combat(run.Hero, battle, run.Seed).Preview(command)!;
            Assert.True(run.Play(new Decision.Act(command)));
            Assert.Equal(turn.Events, run.LastTurn!.Events);
        }
        Assert.Equal(5, run.Cleared);
        Assert.Equal(expected.Prize, run.LastRewards!.Drops[1]);
        var copy = Reload(run);
        Assert.Contains(expected.Prize, copy.Hero.Inventory.Bag);
        var review = new BattleReview(copy, 5);
        Assert.Equal(expected, review.Opening.Room.Hunt);
        Assert.Equal(run.LastTurn!.Events, review.Turns[^1].Result.Events);
    }

    [Theory]
    [InlineData("talent")]
    [InlineData("skill")]
    [InlineData("support")]
    public void OldRunsKeepClassicEncountersWhenUsingNewContent(string feature)
    {
        var run = EchoCheckpoint.Before(9);
        Assert.Equal(Save(run), Save(Reload(run)));
        Assert.Contains("\"Version\":1", Save(run));
        Assert.DoesNotContain("Encounters", Save(run));
        if (feature == "talent") Assert.True(run.Play(new Decision.Refund()));
        if (feature == "support")
            foreach (var link in run.Hero.Supports(SkillId.SteelStrike))
                Assert.True(run.Play(new Decision.Unlink(link)));
        Decision change = feature switch
        {
            "talent" => new Decision.Learn(Talent.Temper),
            "skill" => new Decision.SetSkill(0, SkillId.Hex),
            _ => new Decision.Link(Support.Confluence, SkillId.SteelStrike)
        };
        Assert.True(run.Play(change));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        var saved = Save(run);
        Assert.Contains("\"Version\":8", saved);
        Assert.Contains("\"Encounters\":\"Classic\"", saved);
        Assert.Throws<InvalidDataException>(() => Load(saved.Replace("\"Version\":8", "\"Version\":7")));
        Assert.Equal(saved, Save(Load(saved)));
    }

    [Fact]
    public void AtlasCheckpointsPreserveTheStakeAndNeverDepositItTwice()
    {
        var run = AtlasCheckpoint.Completed();
        Assert.DoesNotContain("\"Version\":7", Save(run));
        Assert.True(run.Play(new Decision.OpenAtlas()));
        var order = new Decision.Venture(District.Foundry, false);
        Assert.True(run.Play(order));
        var turn = new Decision.Act(Command.Guard);
        Assert.True(run.Play(turn));
        string save = Save(run);
        Assert.Contains("\"Version\":7", save);
        Assert.Throws<InvalidDataException>(() => Load(save.Replace("\"Version\":7", "\"Version\":6")));
        var revived = Load(save);
        Assert.Equal(run.LastTurn!.Events, revived.LastTurn!.Events);
        Assert.Equal(run.Battle!.Room.Visit!.Prize.Drops[0].Affixes.ToArray(),
            revived.Battle!.Room.Visit!.Prize.Drops[0].Affixes.ToArray());
        AtlasCheckpoint.Finish(revived);
        var fork = Reload(revived);
        Assert.Equal(CampaignState.Crossroads, fork.State);
        Assert.Equal(revived.Hero.Health, fork.Hero.Health);
        Assert.Equal(revived.Atlas!.TripTurns, fork.Atlas!.TripTurns);
        Assert.Equal(revived.Atlas.Alarm, fork.Atlas.Alarm);
        int coins = fork.Hero.Gold, items = fork.Hero.Inventory.Bag.Count;
        var cargo = fork.Atlas.Cargo;
        Assert.True(fork.Play(new Decision.Extract()));
        var home = Reload(Reload(fork));
        Assert.Equal(coins + cargo.Gold, home.Hero.Gold);
        Assert.Equal(items + 1, home.Hero.Inventory.Bag.Count);
        Assert.Equal(fork.History, home.History);
        Assert.Equal(ReturnKind.Extracted, home.Atlas!.LastReturn!.Kind);
        Assert.False(home.Play(new Decision.Extract()));
    }

    [Fact]
    public void FallenExpeditionAndEarlierSealsSurviveTheNextLoadAndAttempt()
    {
        var run = AtlasCheckpoint.Open();
        AtlasCheckpoint.Conquer(run, District.Observatory);
        Assert.True(run.Play(new Decision.Carry(Keepsake.Lens)));
        // A geared Berserker can clear this district with basic attacks alone.
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        var order = new Decision.Venture(District.Gardens, true);
        Assert.True(run.Play(order));
        AtlasCheckpoint.Lose(run);
        var again = Reload(run);
        Assert.Equal(Keepsake.Lens, again.Hero.Keepsake);
        Assert.Equal(District.Observatory, Assert.Single(again.Atlas!.Seals));
        Assert.Equal(ReturnKind.Lost, again.Atlas.LastReturn!.Kind);
        int failed = again.Depth;
        Assert.Equal(failed, Assert.Single(again.Atlas.Losses));
        Assert.True(again.Play(order));
        var review = new BattleReview(Reload(again), failed);
        Assert.Equal(Keepsake.Lens, review.Hero.Keepsake);
        Assert.NotNull(review.Defeat);
        Assert.Equal(run.LastTurn!.Events, review.Turns[^1].Result.Events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SchoolsAndEngravingRebuildTheHistoricalLoadout(bool trainFirst)
    {
        var run = EchoCheckpoint.Before(13);
        var hero = run.Hero;
        var school = new Decision.Train(Discipline.Rend);
        if (trainFirst) Assert.True(run.Play(school));
        var slot = hero.Inventory.Equipped.First(p => Sigils.Accepts(p.Value)).Key;
        Assert.True(run.Play(new Decision.Unequip(slot)));
        int index = hero.Inventory.Bag.Count - 1;
        Assert.True(run.Play(new Decision.Inscribe(index, Sigil.Cistern)));
        Assert.Contains("\"Version\":6", Save(run));
        Assert.True(run.Play(new Decision.Equip(index, slot)));
        if (!trainFirst) Assert.True(run.Play(school));
        Assert.True(run.Play(new Decision.Train(Discipline.Feast)));
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        var saved = Save(run);
        Assert.Throws<InvalidDataException>(() => Load(saved.Replace("\"Version\":6", "\"Version\":5")));
        var loaded = Load(saved);
        Assert.Equal(run.History, loaded.History);
        Assert.Equal(hero.Shards, loaded.Hero.Shards);
        Assert.Equal(hero.Stats(), loaded.Hero.Stats());
        Assert.True(loaded.Hero.Stats().Has(Sigil.Cistern));
        Assert.Equal(Discipline.Rend, loaded.Hero.School);
        Assert.Equal(Discipline.Feast, loaded.Hero.Mastery);
        Assert.Equal(loaded.Hero.Stats().Mana, loaded.Battle!.Mana);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChargeAndFreeDrinksRemainDeterministicAcrossVersionFive(bool attune)
    {
        var run = EchoCheckpoint.Before(4);
        if (attune)
        {
            Assert.True(run.Play(new Decision.Attune(Aura.Ward)));
            Assert.Contains("\"Version\":5", Save(run));
            Assert.True(run.Play(new Decision.SwitchSkills()));
            Assert.True(run.Play(new Decision.Attune(Aura.Ember)));
        }
        Assert.True(run.Play(new Decision.Enter(Route.Boss)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        var charged = Reload(run);
        Assert.True(charged.Battle!.CanEmpower(charged.Hero));
        if (!attune) Assert.Contains("\"Version\":1", Save(charged));
        var attack = Command.Empower(SkillId.Basic);
        var preview = new Combat(charged.Hero, charged.Battle, charged.Seed).Preview(attack)!;
        Assert.True(charged.Play(new Decision.Act(attack)));
        Assert.Equal(preview.Events, charged.LastTurn!.Events);
        Assert.True(charged.Play(new Decision.Act(Command.Flask)));
        var json = Save(charged);
        Assert.Contains("\"Version\":5", json);
        Assert.Throws<InvalidDataException>(() => Load(json.Replace("\"Version\":5", "\"Version\":4")));
        var restored = Load(json);
        var review = new BattleReview(restored, 4);
        Assert.Equal(preview.Events, review.Turns[^2].Result.Events);
        Assert.Equal(1, restored.Battle!.BuffTurns);
        Assert.Equal(0, restored.Battle.Charge);
        Assert.Equal(SkillId.Basic, restored.Battle.LastAttack);
        Assert.Equal(attune ? Aura.Ember : Aura.None, review.Hero.ActiveSet.Aura);
        if (attune) Assert.Equal(Aura.Ward, review.Hero.ReserveSet!.Aura);
    }

    [Fact]
    public void TrophySlotAndFacetAreVersionedAndSurviveCombatReplay()
    {
        var run = EchoCheckpoint.Before(9);
        var older = Save(run);
        Assert.Contains("\"Version\":1", older);
        Assert.True(run.Hero.Trophies.SetEquals(Load(older).Hero.Trophies));
        var id = run.Hero.Trophies.First();
        Assert.True(run.Play(new Decision.SetSkill(3, id)));
        Assert.Contains("\"Version\":4", Save(run));
        var (first, second) = Facets.For(id);
        Assert.True(run.Play(new Decision.Shape(id, first)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Shape(id, second)));
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(id))));
        var json = Save(run);
        Assert.Throws<InvalidDataException>(() => Load(json.Replace("\"Version\":4", "\"Version\":3")));
        var restored = Load(json);
        Assert.Equal(second, restored.Hero.ActiveSet.FacetOf(id));
        Assert.Equal(first, restored.Hero.ReserveSet!.FacetOf(id));
        Assert.Equal(run.LastTurn!.Events, new BattleReview(restored, 9).Turns[^1].Result.Events);
    }

    [Fact]
    public void AnInterruptedMoveMatchesPreviewAndCannotBeRepeatedAfterReloading()
    {
        var run = EchoCheckpoint.Before(4);
        Assert.True(run.Play(new Decision.Enter(Route.Boss)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        var command = Command.Interrupt(SkillId.Basic);
        var forecast = new Combat(run.Hero, run.Battle!, run.Seed).Preview(command)!;
        Assert.Contains("\"Version\":1", Save(run));
        Assert.True(run.Play(new Decision.Act(command)));
        Assert.Equal(forecast.Events, run.LastTurn!.Events);
        var json = Save(run);
        Assert.Contains("\"Version\":3", json);
        Assert.Contains("\"Kind\":\"Interrupt\"", json);
        Assert.Throws<InvalidDataException>(() => Load(json.Replace("\"Version\":3", "\"Version\":2")));
        Assert.Throws<InvalidDataException>(() => Load(json.Replace("\"Version\":3", "\"Version\":1")));
        var restored = Load(json);
        var last = new BattleReview(restored, 4).Turns[^1];
        Assert.True(last.Before.CanInterrupt(0));
        Assert.Equal(command, last.Command);
        Assert.Equal(forecast.Events, last.Result.Events);
        Assert.True(last.Result.Next.InterruptSpent);
        Assert.Equal(forecast.Next.Mana, restored.Battle!.Mana);
        Assert.True(restored.Battle.InterruptSpent);
        Assert.False(restored.Play(new Decision.Act(command)));
        Assert.Equal(json, Save(restored));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SwitchingAndSigningInEitherOrderKeepBothLoadouts(bool signFirst)
    {
        var run = EchoCheckpoint.Before();
        var order = new Decision.Sign(ContractKind.Haste, Slot.Belt);
        if (signFirst) Assert.True(run.Play(order));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.SetSkill(1, SkillId.FireBall)));
        if (!signFirst) Assert.True(run.Play(order));
        var json = Save(run);
        Assert.Contains("\"Version\":3", json);
        Assert.Contains("\"action\":\"switchSkills\"", json);
        Assert.Throws<InvalidDataException>(() => Load(json.Replace("\"Version\":3", "\"Version\":2")));
        var restored = Load(json);
        Assert.Equal(json, Save(restored));
        Assert.Equal(2, restored.Hero.ActiveSet.Number);
        Assert.Equal(SkillId.FireBall, restored.Hero.Skills[1]);
        Assert.False(restored.Hero.Links.ContainsKey(Support.OnGuard));
        Assert.True(restored.Play(new Decision.SwitchSkills()));
        Assert.Equal(SkillId.Sunder, restored.Hero.Links[Support.OnGuard]);
        Assert.Equal(order, restored.Contract!.Order);
        Assert.True(restored.Play(new Decision.Enter(Route.Shelter)));
        var review = new BattleReview(Reload(restored), 17);
        Assert.Equal(1, review.Hero.ActiveSet.Number);
        Assert.Equal(SkillId.FireBall, review.Hero.ReserveSet!.Skills[1]);
    }

    [Fact]
    public void SigningUpgradesOnlyThisReplayAndRestoresItsMidBattlePromise()
    {
        var campaign = EchoCheckpoint.Before();
        string unsigned = Save(campaign);
        Assert.Contains("\"Version\":1", unsigned);
        var run = Load(unsigned);
        var order = new Decision.Sign(ContractKind.Pilgrimage, Slot.Weapon2, WeaponItemTypeEnum.Shield);
        var expected = run.Offer(order)!.Reward;
        Assert.True(run.Play(order));
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        string signed = Save(run);
        Assert.Contains("\"Version\":2", signed);
        Assert.Contains("\"action\":\"contract\"", signed);
        Assert.Throws<InvalidDataException>(() => Load(signed.Replace("\"Version\":2", "\"Version\":1")));
        Assert.Throws<InvalidDataException>(() => Load(signed.Replace("\"Kind\":\"Pilgrimage\"", "\"Kind\":\"Unknown\"")));
        var restored = Load(signed);
        var contract = restored.Contract!;
        Assert.Same(contract, restored.Battle!.Contract);
        Assert.Equal(order, contract.Order);
        Assert.Equal(1, contract.Turns);
        Assert.True(contract.Active);
        Assert.Equal(Route.Altar, Assert.Single(contract.Visited));
        Assert.Equal(expected.Affixes.ToArray(), contract.Reward.Affixes.ToArray());
        Assert.Equal(run.Hero.Shards, restored.Hero.Shards);
        Assert.Equal(signed, Save(restored));
        Assert.Equal(unsigned, Save(campaign));
    }

    [Fact]
    public void WonContractGrantsThePreviewedItemOnceAndItsCraftSurvivesReplay()
    {
        var run = EchoCheckpoint.Before();
        var choice = new Decision.Sign(ContractKind.Abstinence, Slot.Ring1);
        int start = run.History.Count;
        var preview = run.Offer(choice)!.Reward;
        Assert.True(run.Play(choice));
        foreach (var decision in EchoCheckpoint.Through(20).Skip(start))
        {
            Assert.True(run.Play(decision));
            if (run.Cleared == 19) break;
        }
        Assert.True(run.LastTurn!.Next.Contract!.Fulfilled);
        Assert.Null(run.Contract);
        var reward = run.LastRewards!.Drops[^1];
        Assert.Equal(preview.Affixes.ToArray(), reward.Affixes.ToArray());
        Assert.Equal(preview.Type, reward.Type);
        var bag = run.Hero.Inventory.Bag;
        Assert.Same(reward, bag[^1]);
        Assert.Single(bag, item => ReferenceEquals(item, reward));
        Assert.True(run.Play(new Decision.Forge(bag.Count - 1)));
        var restored = Reload(run);
        Assert.Null(restored.Contract);
        Assert.Equal(run.Hero.Shards, restored.Hero.Shards);
        Assert.Equal(bag.Count, restored.Hero.Inventory.Bag.Count);
        var forged = restored.Hero.Inventory.Bag[^1];
        Assert.Equal(4, forged.Affixes.Length);
        Assert.Equal(preview.Affixes, forged.Affixes.Take(3));
        Assert.Equal(bag[^1].Affixes.ToArray(), forged.Affixes.ToArray());
        var third = new BattleReview(restored, 19);
        Assert.Equal(2, third.Opening.Contract!.Wins);
        Assert.True(third.Turns[^1].Result.Next.Contract!.Fulfilled);
        Assert.True(restored.Play(new Decision.Enter(Route.Boss)));
        Assert.Null(restored.Battle!.Contract);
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
        Assert.Equal(4, second.Result.Next.Mana);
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

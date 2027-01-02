using System.Text.Json;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ReplayTests
{
    private static Campaign ReadRecordedDecisions(Campaign run, string actions)
    {
        using var file = new SaveFile();
        file.Store.Write(run);
        using var document = JsonDocument.Parse(actions);
        int position = 0;
        foreach (var order in document.RootElement.EnumerateArray())
            file.Store.Sql("INSERT INTO decision(attempt,position,payload) SELECT attempt,$1,$2 FROM campaign",
                (++position).ToString(), order.GetRawText());
        file.Store.Sql("UPDATE campaign SET history_length=$1", position.ToString());
        return file.Store.Read()!;
    }

    // The preview ends with the hero's own action. A committed turn also
    // includes everything that happens before the next input.
    private static Forecast PlayAndCheck(Campaign run, Command command)
    {
        var combat = new Combat(run.Hero, run.Battle!, run.Seed);
        var preview = combat.Preview(command);
        Assert.NotNull(preview);
        var expected = combat.Commit(command);
        Assert.NotNull(expected);
        Assert.True(run.Play(new Decision.Act(command)));
        Assert.Equal(preview.Events, run.LastTurn!.Events.Take(preview.Events.Count));
        Assert.Equal(expected.Events, run.LastTurn.Events);
        Assert.Equal(expected.Next.Time, run.LastTurn.Next.Time);
        Assert.Equal(expected.Next.HeroReadiness, run.LastTurn.Next.HeroReadiness);
        return expected;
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
    public void EveryClassUsesTheCurrentRulesFromTheFirstDecision(CharacterClassEnum kind)
    {
        var run = Campaign.Start("Сова", kind, 37);
        using var file = new SaveFile();
        file.Store.Write(run);
        Assert.Equal(RulesEdition.Version.ToString(), file.Store.Sql("SELECT version FROM campaign"));
        Assert.Equal(RulesEdition.Solo.ToString(), file.Store.Sql("SELECT revision FROM campaign"));
        Assert.Equal(kind, file.Store.Read()!.Hero.Class);
        Assert.True(run.Play(new Decision.Learn(Talent.Vigor)));
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(run.Hero.Profile.First))));
        var copy = SaveFile.Reload(run);
        Assert.Equal(run.State, copy.State);
        Assert.Equal(run.Hero.Stats(), copy.Hero.Stats());
        Assert.Equal(run.Hero.Skills, copy.Hero.Skills);
        Assert.Equal(run.LastTurn!.Events, copy.LastTurn!.Events);
        Assert.Equal(run.LastTurn.Next.LastTarget, copy.LastTurn.Next.LastTarget);
        Assert.Equal(run.LastTurn.Next.Charge, copy.LastTurn.Next.Charge);
        if (copy.Battle != null)
        {
            var next = Command.Attack(run.Hero.Profile.Second);
            var combat = new Combat(run.Hero, run.Battle!, run.Seed);
            var forecast = combat.Preview(next);
            Assert.NotNull(forecast);
            var committed = combat.Commit(next)!;
            Assert.True(copy.Play(new Decision.Act(next)));
            Assert.Equal(forecast.Events, copy.LastTurn!.Events.Take(forecast.Events.Count));
            Assert.Equal(committed.Events, copy.LastTurn.Events);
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
        var run = SaveFile.Reload(baseline);
        for (int i = 0; i < 3; i++)
        {
            var room = run.Scout(Route.Boss);
            var keeper = Assert.Single(room.Enemies);
            Assert.Equal(EnemyKind.Keeper, keeper.Kind);
            Assert.Contains(Uniques.For(Ascendancy.Inquisitor), MonsterLoot.For(room, keeper)!.Value.Items);
        }
        Assert.Equal(baseline.History, run.History);
        foreach (var copy in new[] { baseline, run })
        {
            Assert.True(copy.Play(new Decision.Enter(Route.Boss)));
            Assert.True(copy.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        }
        Assert.True(run.Play(new Decision.Act(Command.Flask)));
        run = SaveFile.Reload(run);
        var combat = new Combat(run.Hero, run.Battle!, run.Seed);
        foreach (var skill in run.Hero.Skills) Assert.NotNull(combat.Preview(Command.Attack(skill)));
        Assert.Null(run.LastRewards);
        AtlasCheckpoint.Finish(baseline);
        AtlasCheckpoint.Finish(run);
        var expected = Uniques.For(Ascendancy.Inquisitor);
        Assert.Same(expected, Assert.Single(baseline.LastRewards!.Drops.Skip(2)));
        foreach (var copy in new[] { run, SaveFile.Reload(run) })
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
        run = SaveFile.Reload(run);
        Assert.Equal(expected, run.Battle!.Room.Hunt);
        while (run.Battle is { } battle)
        {
            var command = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, empower: true);
            PlayAndCheck(run, command);
        }
        Assert.Equal(5, run.Cleared);
        Assert.Equal(expected.Prize, run.LastRewards!.Drops[1]);
        var copy = SaveFile.Reload(run);
        Assert.Contains(expected.Prize, copy.Hero.Inventory.Bag);
        var review = new BattleReview(copy, 5);
        Assert.Equal(expected, review.Opening.Room.Hunt);
        Assert.Equal(run.LastTurn!.Events, review.Turns[^1].Result.Events);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(999)]
    public void InvalidHeaderIsRejectedBeforeReadingActions(int version)
    {
        using var file = new SaveFile();
        var run = Campaign.Start("Ива", CharacterClassEnum.Mage, 1);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        file.Store.Write(run);
        file.Store.Sql("UPDATE campaign SET version=$1", version.ToString());
        file.Store.Sql("UPDATE decision SET payload='{}'");
        var error = Assert.Throws<InvalidDataException>(file.Store.Read);
        Assert.Contains($"Версия журнала {version}", error.Message);
        Assert.Contains("несовместима", error.Message);
    }

    [Fact]
    public void AtlasCheckpointsPreserveTheStakeAndNeverDepositItTwice()
    {
        var run = AtlasCheckpoint.Completed();
        Assert.True(run.Play(new Decision.OpenAtlas()));
        var order = new Decision.Venture(District.Foundry, false);
        Assert.True(run.Play(order));
        var turn = new Decision.Act(Command.Guard);
        Assert.True(run.Play(turn));
        var revived = SaveFile.Reload(run);
        Assert.Equal(run.LastTurn!.Events, revived.LastTurn!.Events);
        Assert.Equal(run.Battle!.Room.Visit!.Prize.Drops[0].Affixes.ToArray(),
            revived.Battle!.Room.Visit!.Prize.Drops[0].Affixes.ToArray());
        AtlasCheckpoint.Finish(revived);
        var fork = SaveFile.Reload(revived);
        Assert.Equal(CampaignState.Crossroads, fork.State);
        Assert.Equal(revived.Hero.Health, fork.Hero.Health);
        Assert.Equal(revived.Atlas!.TripTurns, fork.Atlas!.TripTurns);
        Assert.Equal(revived.Atlas.Alarm, fork.Atlas.Alarm);
        int coins = fork.Hero.Gold, items = fork.Hero.Inventory.Bag.Count;
        var cargo = fork.Atlas.Cargo;
        Assert.True(fork.Play(new Decision.Extract()));
        var home = SaveFile.Reload(SaveFile.Reload(fork));
        Assert.Equal(coins + cargo.Gold, home.Hero.Gold);
        Assert.Equal(items + cargo.Drops.Length, home.Hero.Inventory.Bag.Count);
        Assert.Equal(fork.History, home.History);
        Assert.Equal(ReturnKind.Extracted, home.Atlas!.LastReturn!.Kind);
        Assert.False(home.Play(new Decision.Extract()));
    }

    [Theory]
    [InlineData(45143, District.Foundry, SkillId.EmberWard, UniqueId.None)]
    [InlineData(45975, District.Foundry, SkillId.Basic, UniqueId.EmberRing)]
    [InlineData(45081, District.Gardens, SkillId.DistillVenom, UniqueId.None)]
    [InlineData(45186, District.Gardens, SkillId.Basic, UniqueId.TwinFangs)]
    public void NewFindsSurviveASaveAtTheForkButRequireExtraction(int seed, District district, SkillId page, UniqueId unique)
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(seed);
        var order = new Decision.Venture(district, false);
        var ordinary = run.Scout(order)!.Visit!.Prize;
        var breach = SaveFile.Reload(run).Scout(order with { Peril = true })!.Visit!.Prize;
        Assert.Equal(ordinary.Trophies.ToArray(), breach.Trophies.ToArray());
        Assert.Equal(ordinary.Drops.Where(i => i.Unique != UniqueId.None), breach.Drops.Where(i => i.Unique != UniqueId.None));
        var bar = run.Hero.Skills.ToArray();
        int inBag = run.Hero.Inventory.Bag.Count(i => i.Unique == unique);
        Assert.True(run.Play(order));
        AtlasCheckpoint.Finish(run);
        var fork = SaveFile.Reload(run);
        Assert.Equal(CampaignState.Crossroads, fork.State);
        var cargo = fork.Atlas!.Cargo;
        Assert.Equal(ordinary.Trophies.ToArray(), cargo.Trophies.ToArray());
        Assert.Equal(ordinary.Drops.Select(i => i.Unique), cargo.Drops.Select(i => i.Unique));
        if (unique == UniqueId.None)
        {
            Assert.Contains(page, cargo.Trophies);
            Assert.False(fork.Hero.Knows(page));
        }
        else
        {
            Assert.Contains(Uniques.Get(unique), cargo.Drops);
            Assert.Equal(run.Collected.Contains(unique), fork.Collected.Contains(unique));
            Assert.Equal(inBag, fork.Hero.Inventory.Bag.Count(i => i.Unique == unique));
        }
        Assert.True(fork.Play(new Decision.Extract()));
        var home = SaveFile.Reload(fork);
        Assert.Equal(bar, home.Hero.Skills);
        if (unique == UniqueId.None) Assert.True(home.Play(new Decision.SetSkill(3, page)));
        else
        {
            Assert.Equal(inBag + 1, home.Hero.Inventory.Bag.Count(i => i.Unique == unique));
            Assert.Contains(unique, RunBook.Empty.Record(home).Knowledge.Items);
        }
        Assert.False(home.Play(new Decision.Extract()));
    }

    [Fact]
    public void AScoutedEssenceIsBankedOnceOnExtractionOrLostWithoutTouchingEarlierStock()
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(47001);
        var order = new Decision.Venture(District.Foundry, false);
        var type = Assert.Single(run.Scout(order)!.Visit!.Prize.Essences);
        Assert.Equal(DamageType.PhysicalDamage, type);
        Assert.Equal(type, Assert.Single(SaveFile.Reload(run).Scout(order with { Peril = true })!.Visit!.Prize.Essences));
        int stock = run.Hero.EssenceCount(type);
        Assert.True(stock > 0);
        Assert.True(run.Play(order));
        AtlasCheckpoint.Finish(run);
        var take = SaveFile.Reload(run);
        Assert.Equal(type, Assert.Single(take.Atlas!.Cargo.Essences));
        Assert.Equal(stock, take.Hero.EssenceCount(type));
        Assert.True(take.Play(new Decision.Extract()));
        Assert.Empty(take.Atlas.Cargo.Essences);
        Assert.False(take.Play(new Decision.Extract()));
        Assert.Equal(stock + 1, SaveFile.Reload(take).Hero.EssenceCount(type));
        Assert.True(run.Play(order with { Peril = true }));
        AtlasCheckpoint.Lose(run);
        var lost = SaveFile.Reload(run);
        Assert.Empty(lost.Atlas!.Cargo.Essences);
        Assert.Equal(type, Assert.Single(lost.Atlas.LastReturn!.Cargo.Essences));
        Assert.Equal(stock, lost.Hero.EssenceCount(type));
    }

    [Theory]
    [InlineData(47006, 11, 1, DamageType.HolyDamage, 2)]
    [InlineData(47109, 15, 1, DamageType.FireDamage, 4)]
    [InlineData(47052, 11, 1, DamageType.PhysicalDamage, 1)]
    [InlineData(47165, 12, 0, DamageType.MagicalDamage, Modifier.ExceptionalTier)]
    [InlineData(47317, 8, 1, DamageType.MagicalDamage, Modifier.ExceptionalTier)]
    public void BothCraftsReplayFromActualRewardsBeforeAndAfterEachPayment(
        int seed, int index, int affix, DamageType type, int finalTier)
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(seed);
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        var before = SaveFile.Reload(run);
        int stock = run.Hero.EssenceCount(type), shards = run.Hero.Shards;
        var refine = new Decision.Refine(index, affix, type);
        var temper = new Decision.Temper(index, affix);
        Assert.True(run.Play(refine));
        Assert.False(run.Play(refine));
        Assert.True(before.Play(refine));
        var after = SaveFile.Reload(run);
        Assert.Equal(1, after.EssenceCrafts);
        Assert.Equal(stock - 1, after.Hero.EssenceCount(type));
        Assert.Equal(shards - 4, after.Hero.Shards);
        var edited = after.Hero.Inventory.Bag[index];
        Assert.True(edited.Refined);
        Assert.All(DamageParts.Types, damage => Assert.Null(EssencePlan.Create(edited, affix, damage)));
        Assert.Equal(edited.Affixes.ToArray(), before.Hero.Inventory.Bag[index].Affixes.ToArray());
        Assert.Equal(edited.Affixes.ToArray(), run.Hero.Inventory.Bag[index].Affixes.ToArray());
        Assert.False(edited.Sealed);
        Assert.Equal(finalTier == 2 ? 2 : 1, edited.Affixes[affix].Tier);
        if (finalTier == 2)
        {
            Assert.False(after.Play(temper));
            Assert.Equal(run.History, after.History);
            return;
        }
        Assert.True(run.Play(temper));
        Assert.True(after.Play(temper));
        var copy = SaveFile.Reload(after);
        var result = copy.Hero.Inventory.Bag[index];
        Assert.Equal(finalTier, result.Affixes[affix].Tier);
        Assert.Equal(affix, result.TemperedAffix);
        Assert.Equal(run.Hero.Inventory.Bag[index].Affixes.ToArray(), result.Affixes.ToArray());
        Assert.Equal(2, copy.EssenceCrafts);
        Assert.Equal(stock - 3, copy.Hero.EssenceCount(type));
        Assert.Equal(shards - 16, copy.Hero.Shards);
        Assert.False(copy.Play(temper));
        Assert.False(copy.Play(new Decision.Forge(index, affix)));
        Assert.Equal(run.History, copy.History);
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
        var again = SaveFile.Reload(run);
        Assert.Equal(Keepsake.Lens, again.Hero.Keepsake);
        Assert.Equal(District.Observatory, Assert.Single(again.Atlas!.Seals));
        Assert.Equal(ReturnKind.Lost, again.Atlas.LastReturn!.Kind);
        int failed = again.Depth;
        Assert.Equal(failed, Assert.Single(again.Atlas.Losses));
        Assert.True(again.Play(order));
        var review = new BattleReview(SaveFile.Reload(again), failed);
        Assert.Equal(Keepsake.Lens, review.Hero.Keepsake);
        Assert.NotNull(review.Defeat);
        Assert.Equal(run.LastTurn!.Events, review.Turns[^1].Result.Events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PathTalentsAndEngravingRebuildTheHistoricalLoadout(bool trainFirst)
    {
        var run = EchoCheckpoint.Before(13);
        var hero = run.Hero;
        var root = new Decision.Train(Discipline.Rend);
        if (trainFirst) Assert.True(run.Play(root));
        var slot = hero.Inventory.Equipped.First(p => Sigils.Accepts(p.Value)).Key;
        Assert.True(run.Play(new Decision.Unequip(slot)));
        int index = hero.Inventory.Bag.Count - 1;
        Assert.True(run.Play(new Decision.Inscribe(index, Sigil.Cistern)));
        Assert.True(run.Play(new Decision.Equip(index, slot)));
        if (!trainFirst) Assert.True(run.Play(root));
        Assert.True(run.Play(new Decision.Train(Discipline.Feast)));
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        var loaded = SaveFile.Reload(run);
        Assert.Equal(run.History, loaded.History);
        Assert.Equal(hero.Shards, loaded.Hero.Shards);
        Assert.Equal(hero.Stats(), loaded.Hero.Stats());
        Assert.True(loaded.Hero.Stats().Has(Sigil.Cistern));
        Assert.True(loaded.Hero.Disciplines.SetEquals([Discipline.Rend, Discipline.Feast]));
        Assert.Equal(1, loaded.Hero.PathPoints);
        Assert.Equal(loaded.Hero.Stats().Mana, loaded.Battle!.Mana);
    }

    [Theory]
    [InlineData(Talent.MagicToFire)]
    [InlineData(Talent.BurnToPoison)]
    public void FireAndPoisonSurviveSwitchingLoadoutsAndReviewingTheResult(Talent final)
    {
        var run = EchoCheckpoint.Before(17);
        var fresh = SaveFile.Reload(run);
        Assert.True(fresh.Play(new Decision.Refund()));
        var reset = SaveFile.Reload(fresh);
        Assert.Empty(reset.Hero.Learned);
        foreach (var id in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.FractureIgnition, final })
            Assert.True(reset.Play(new Decision.Learn(id)));
        var ready = SaveFile.Reload(reset);
        Assert.True(ready.Play(new Decision.SwitchSkills()));
        Assert.True(ready.Play(new Decision.Enter(Route.Shelter)));
        var command = Command.Attack(SkillId.Sunder);
        var expected = PlayAndCheck(ready, command);
        var loaded = SaveFile.Reload(ready);
        Assert.Equal(2, loaded.Hero.ActiveSet.Number);
        Assert.True(loaded.Hero.Has(final));
        Assert.Equal(expected.Events, loaded.LastTurn!.Events);
        Assert.Equal(expected.Events, new BattleReview(loaded, 17).Turns[^1].Result.Events);
    }

    [Fact]
    public void AShortcutSurvivesTwoReloadsWithoutGrantingTheSkippedTalent()
    {
        var run = EchoCheckpoint.Before(17);
        Assert.True(run.Play(new Decision.Refund()));
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher, Talent.Meteor })
            Assert.True(run.Play(new Decision.Learn(id)));
        var camp = SaveFile.Reload(run);
        Assert.True(camp.Play(new Decision.Learn(Talent.SawEdge)));
        Assert.True(camp.Play(new Decision.Enter(Route.Shelter)));
        var expected = PlayAndCheck(camp, Command.Attack(SkillId.Sunder));
        var restored = SaveFile.Reload(camp);
        Assert.True(restored.Hero.Has(Talent.SawEdge));
        Assert.False(restored.Hero.Has(Talent.Temper));
        Assert.Equal(restored.Hero.Level - 5, restored.Hero.Points);
        Assert.Equal(camp.History, restored.History);
        Assert.Equal(expected.Events, new BattleReview(restored, 17).Turns[^1].Result.Events);
    }

    [Fact]
    public void ARefundAndNewBranchAreReplayedBeforeTheNextFight()
    {
        var run = EchoCheckpoint.Before(17);
        var gold = run.Hero.Gold;
        Assert.True(run.Play(new Decision.Train(Discipline.BloodOath)));
        Assert.True(run.Play(new Decision.Train(Discipline.LastWall)));
        Assert.True(run.Play(new Decision.RefundPath()));
        Assert.True(run.Play(new Decision.Train(Discipline.Bloodlust)));
        Assert.True(run.Play(new Decision.Train(Discipline.Frenzy)));
        var restored = SaveFile.Reload(run);
        Assert.Equal(run.History, restored.History);
        Assert.Equal(gold - PathTalents.RefundPrice, restored.Hero.Gold);
        Assert.True(restored.Hero.Disciplines.SetEquals([Discipline.Bloodlust, Discipline.Frenzy]));
        Assert.Equal(2, restored.Hero.PathPoints);
        Assert.Equal(Ascendancy.Berserker, restored.Hero.Path);
        Assert.True(restored.Hero.Learned.SetEquals(run.Hero.Learned));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChargeAndFreeDrinksRemainDeterministicWithBothSkillSets(bool attune)
    {
        var run = EchoCheckpoint.Before(4);
        if (attune)
        {
            Assert.True(run.Play(new Decision.Attune(Aura.Ward)));
            Assert.True(run.Play(new Decision.SwitchSkills()));
            Assert.True(run.Play(new Decision.Attune(Aura.Ember)));
        }
        Assert.True(run.Play(new Decision.Enter(Route.Boss)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        var charged = SaveFile.Reload(run);
        Assert.True(charged.Battle!.CanEmpower(charged.Hero));
        var attack = Command.Empower(SkillId.Basic);
        var expected = PlayAndCheck(charged, attack);
        Assert.True(charged.Play(new Decision.Act(Command.Flask)));
        var restored = SaveFile.Reload(charged);
        var review = new BattleReview(restored, 4);
        Assert.Equal(expected.Events, review.Turns[^2].Result.Events);
        Assert.Equal(expected.Next.Time, restored.Battle!.Time);
        Assert.Equal(expected.Next.HeroReadiness, restored.Battle.HeroReadiness);
        Assert.Equal(expected.Next.HeroActions, restored.Battle.HeroActions);
        Assert.Equal(1, restored.Battle.BuffTurns);
        Assert.Equal(0, restored.Battle.Charge);
        Assert.Equal(SkillId.Basic, restored.Battle.LastAttack);
        Assert.Equal(attune ? Aura.Ember : Aura.None, review.Hero.ActiveSet.Aura);
        if (attune) Assert.Equal(Aura.Ward, review.Hero.ReserveSet!.Aura);
    }

    [Fact]
    public void TrophySlotAndFacetSurviveCombatReplay()
    {
        var run = EchoCheckpoint.Before(17);
        Assert.True(run.Hero.Trophies.SetEquals(SaveFile.Reload(run).Hero.Trophies));
        var id = run.Hero.Trophies.First();
        Assert.True(run.Play(new Decision.SetSkill(3, id)));
        var facets = Facets.For(id);
        var (first, second) = (facets[0], facets[1]);
        Assert.True(run.Play(new Decision.Shape(id, first)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Shape(id, second)));
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(id))));
        var restored = SaveFile.Reload(run);
        Assert.Equal(second, restored.Hero.ActiveSet.FacetOf(id));
        Assert.Equal(first, restored.Hero.ReserveSet!.FacetOf(id));
        Assert.Equal(run.LastTurn!.Events, new BattleReview(restored, 17).Turns[^1].Result.Events);
    }

    [Theory]
    [InlineData(false, EventKind.Interrupted)]
    [InlineData(true, EventKind.MissedInterrupt)]
    public void AnInterruptIsSpentEvenIfTheGuardianChoosesALightMove(bool guard, EventKind outcome)
    {
        var run = EchoCheckpoint.Before(4);
        Assert.True(run.Play(new Decision.Enter(Route.Boss)));
        Assert.True(run.Play(new Decision.Act(guard ? Command.Guard : Command.Attack(SkillId.Basic))));
        var command = Command.Interrupt(SkillId.Basic);
        var preview = new Combat(run.Hero, run.Battle!, run.Seed).Preview(command)!;
        Assert.Contains(preview.Events, e => e.Kind == EventKind.Marked);
        Assert.DoesNotContain(preview.Events, e => e.Kind is EventKind.Interrupted or EventKind.MissedInterrupt);
        var expected = PlayAndCheck(run, command);
        Assert.Contains(expected.Events, e => e.Kind == outcome);
        using var file = new SaveFile();
        file.Store.Write(run);
        Assert.Contains("\"Kind\":\"Interrupt\"", file.Store.Sql("SELECT group_concat(payload) FROM decision"));
        var restored = file.Store.Read()!;
        var last = new BattleReview(restored, 4).Turns[^1];
        Assert.True(last.Before.CanInterrupt(0));
        Assert.Equal(command, last.Command);
        Assert.Equal(expected.Events, last.Result.Events);
        Assert.True(last.Result.Next.InterruptSpent);
        Assert.Equal(expected.Next.Mana, restored.Battle!.Mana);
        Assert.True(restored.Battle.InterruptSpent);
        Assert.False(restored.Play(new Decision.Act(command)));
        Assert.Equal(run.History, restored.History);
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
        Assert.True(run.Play(new Decision.BuySkill(SkillId.FireBall)));
        Assert.True(run.Play(new Decision.SetSkill(1, SkillId.FireBall)));
        if (!signFirst) Assert.True(run.Play(order));
        using var file = new SaveFile();
        file.Store.Write(run);
        Assert.Contains("\"action\":\"switchSkills\"", file.Store.Sql("SELECT group_concat(payload) FROM decision"));
        var restored = file.Store.Read()!;
        Assert.Equal(run.History, restored.History);
        Assert.Equal(2, restored.Hero.ActiveSet.Number);
        Assert.Equal(SkillId.FireBall, restored.Hero.Skills[1]);
        Assert.False(restored.Hero.Links.ContainsKey(Support.OnGuard));
        Assert.True(restored.Play(new Decision.SwitchSkills()));
        Assert.Equal(SkillId.Sunder, restored.Hero.Links[Support.OnGuard]);
        Assert.Equal(order, restored.Contract!.Order);
        Assert.True(restored.Play(new Decision.Enter(Route.Shelter)));
        var review = new BattleReview(SaveFile.Reload(restored), 17);
        Assert.Equal(1, review.Hero.ActiveSet.Number);
        Assert.Equal(SkillId.FireBall, review.Hero.ReserveSet!.Skills[1]);
    }

    [Fact]
    public void SigningRestoresTheMidBattlePromiseWithoutChangingTheOriginal()
    {
        var campaign = EchoCheckpoint.Before();
        var unsigned = campaign.History.ToArray();
        var run = SaveFile.Reload(campaign);
        var order = new Decision.Sign(ContractKind.Pilgrimage, Slot.Weapon2, WeaponItemTypeEnum.Shield);
        var expected = run.Offer(order)!.Reward;
        Assert.True(run.Play(order));
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        using var file = new SaveFile();
        file.Store.Write(run);
        var restored = file.Store.Read()!;
        Assert.Contains("\"action\":\"contract\"", file.Store.Sql("SELECT group_concat(payload) FROM decision"));
        file.Store.Sql("UPDATE decision SET payload=replace(payload,'Pilgrimage','Unknown')");
        Assert.Throws<InvalidDataException>(file.Store.Read);
        var contract = restored.Contract!;
        Assert.Same(contract, restored.Battle!.Contract);
        Assert.Equal(order, contract.Order);
        Assert.Equal(run.Battle!.Time, contract.Time);
        Assert.Equal((contract.Time + Initiative.Tick - 1) / Initiative.Tick, contract.Turns);
        Assert.True(contract.Active);
        Assert.Equal(Route.Altar, Assert.Single(contract.Visited));
        Assert.Equal(expected.Affixes.ToArray(), contract.Reward.Affixes.ToArray());
        Assert.Equal(run.Hero.Shards, restored.Hero.Shards);
        Assert.Equal(run.History, restored.History);
        Assert.Equal(unsigned, campaign.History);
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
        Assert.Equal(19, run.Cleared);
        Assert.NotNull(run.LastTurn!.Next.Contract);
        Assert.True(run.LastTurn.Next.Contract.Fulfilled);
        Assert.Null(run.Contract);
        var reward = run.LastRewards!.Drops[^1];
        Assert.Equal(preview.Affixes.ToArray(), reward.Affixes.ToArray());
        Assert.Equal(preview.Type, reward.Type);
        var bag = run.Hero.Inventory.Bag;
        Assert.Same(reward, bag[^1]);
        Assert.Single(bag, item => ReferenceEquals(item, reward));
        Assert.True(run.Play(new Decision.Forge(bag.Count - 1)));
        var restored = SaveFile.Reload(run);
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
    public void ReplayingTheRecordedMageFightRestoresTheTreasuryLoot()
    {
        // A recorded playthrough, independent of the current writer and simulation strategy.
        var hero = Campaign.Start("Тарра", CharacterClassEnum.Mage, 6557);
        var run = ReadRecordedDecisions(hero, """
            [
              {"action":"equip","Index":0,"Slot":"Weapon1"},
              {"action":"equip","Index":0,"Slot":"Weapon2"},
              {"action":"enter","Prayer":"None","Route":"Treasury"},
              {"action":"act","Command":{"Kind":"Attack","Skill":"FireBall","Target":0}},
              {"action":"act","Command":{"Kind":"Attack","Skill":"FireBall","Target":0}}
            ]
            """);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(1, run.Cleared);
        var review = new BattleReview(run, 1);
        var enemy = Assert.Single(review.Opening.Enemies);
        Assert.Equal(EnemyKind.Viper, enemy.Kind);
        Assert.Equal(46, enemy.Health);
        var second = review.Turns[1];
        Assert.Equal(23, second.Before.Enemies[0].Health);
        Assert.Equal(1053, review.Opening.Time);
        Assert.Equal(6, review.Opening.Barrier);
        Assert.Equal(2106, second.Before.Time);
        Assert.Equal(43, second.Before.Life);
        Assert.Equal(0, second.Before.Barrier);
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
            new Decision.Unlink(Support.Thrift), new Decision.Link(Support.Rot, SkillId.SteelStrike),
            new Decision.Enter(Route.Altar),
            new Decision.Act(Command.Guard)
        ];
        foreach (var decision in preparation) Assert.True(run.Play(decision), decision.ToString());
        var loaded = SaveFile.Reload(run);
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
    [InlineData(CharacterClassEnum.Shadow, 1, Ascendancy.None)]
    [InlineData(CharacterClassEnum.Mage, 14, Ascendancy.None)]
    [InlineData(CharacterClassEnum.Warrior, 5, Ascendancy.None)]
    [InlineData(CharacterClassEnum.Shadow, 2, Ascendancy.Assassin)]
    [InlineData(CharacterClassEnum.Mage, 1, Ascendancy.Elementalist)]
    [InlineData(CharacterClassEnum.Warrior, 4, Ascendancy.Berserker)]
    public void FullExpeditionKeepsItsResultsAndSpecialization(CharacterClassEnum heroClass, int seed, Ascendancy plan)
    {
        // The original three seeds now end in defeat. Also replay three victories
        // with paid training, including the final guardian pair in the Echo.
        var build = plan == Ascendancy.None ? null : ClassBuilds.For(heroClass, plan);
        var game = new Expedition(heroClass, seed, Strategy.Tactical, build);
        var original = game.Play(training: build == null ? Training.Standard : Training.Path);
        Assert.Equal(build == null ? CampaignState.Fallen : CampaignState.Completed, original.State);
        Assert.NotEqual(Ascendancy.None, original.Hero.Path);
        var loaded = SaveFile.Reload(original);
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
    [InlineData("UPDATE hero SET name=char(27) || '[H'")]
    [InlineData("UPDATE hero SET name=''")]
    [InlineData("UPDATE hero SET class='Other'")]
    [InlineData("UPDATE hero SET class='1'")]
    [InlineData("UPDATE hero SET class='Mage, Mage'")]
    [InlineData("UPDATE campaign SET kind='unknown'")]
    [InlineData("UPDATE campaign SET party_size=2")]
    [InlineData("UPDATE campaign SET history_length=-1")]
    [InlineData("UPDATE campaign SET history_length=16385")]
    [InlineData("UPDATE campaign SET history_length=NULL")]
    [InlineData("UPDATE campaign SET slot=2")]
    [InlineData("INSERT INTO hero(seat,attempt,name,class) SELECT 1,attempt,name,class FROM hero")]
    [InlineData("DELETE FROM hero")]
    public void InvalidCampaignAndHeroRowsCannotStartAReplay(string damage)
    {
        using var file = new SaveFile();
        file.Store.Write(Campaign.Start("Ива", CharacterClassEnum.Mage, 9));
        file.Store.Sql("PRAGMA ignore_check_constraints=ON; " + damage);
        Assert.Throws<InvalidDataException>(file.Store.Read);
        Assert.Throws<InvalidDataException>(file.Store.ReadForReview);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"action":"skip"}""")]
    [InlineData("""{"action":"enter","Route":"Shelter"}""")]
    [InlineData("""{"action":"enter","Prayer":"Return","Route":"Shelter"}""")]
    [InlineData("""{"action":"enter","Prayer":"None"}""")]
    [InlineData("""{"action":"enter","Prayer":"None","Route":"Boss"}""")]
    [InlineData("""{"action":"equip","Slot":"Armor","Index":-1}""")]
    [InlineData("""{"action":"specialize","Path":"Trickster"}""")]
    [InlineData("""{"action":"enter","Prayer":"None","Route":"Shelter"},{"action":"buy","Index":0}""")]
    [InlineData("""{"action":"enter","Prayer":"None","Route":"Shelter"},{"action":"act","Command":{}}""")]
    [InlineData("""{"action":"enter","Prayer":"None","Route":"Shelter"},{"action":"act","Command":{"Kind":"Guard","Skill":"Basic"}}""")]
    [InlineData("""{"action":"enter","Prayer":"None","Route":"Shelter"},{"action":"act","Command":{"Kind":"Guard","Skill":"Basic","Target":2}}""")]
    public void InvalidHistoryNeverReturnsAPartialRun(string actions)
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Mage, 9);
        Assert.Throws<InvalidDataException>(() => ReadRecordedDecisions(run, $"[{actions}]"));
    }
}

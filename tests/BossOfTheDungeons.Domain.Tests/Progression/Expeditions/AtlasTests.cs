using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class AtlasTests
{
    [Fact]
    public void EachCircleKeepsThePathsChosenByThatPointInTheJourney()
    {
        var journey = new AtlasJourney();
        var mage = Battles.Arena.Hero(CharacterClassEnum.Mage);
        Assert.True(journey.Hero.Specialize(Ascendancy.Berserker, Dungeon.FinalDepth));
        Character[] roster = [journey.Hero, mage];

        void Crown()
        {
            foreach (var district in Enum.GetValues<District>())
            {
                do
                {
                    var room = journey.Scout(district);
                    journey.City.Depart(room.Visit!);
                    journey.City.Advance(4, room.Depth, true, roster);
                } while (journey.City.Active != null);
            }
        }

        Crown();
        Assert.True(mage.Specialize(Ascendancy.Elementalist, Dungeon.FinalDepth));
        Crown();
        Assert.Equal([Ascendancy.Berserker, Ascendancy.None], journey.City.Circles[0].PathsBySeat);
        Assert.Equal([Ascendancy.Berserker, Ascendancy.Elementalist], journey.City.Circles[1].PathsBySeat);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PagesTravelInCargoAndCannotBeRolledAgainBeforeReturning(bool lose)
    {
        var hero = Battles.Arena.Hero();
        var atlas = new Atlas();
        var order = new Decision.Venture(District.Gardens, false);
        // Choose a roll where ignoring the first page would produce a duplicate.
        var random = Enumerable.Range(0, 10000).Select(seed => new RunRandom(seed)).First(r =>
        {
            var prize = atlas.Scout(r, order, hero.Trophies)!.Visit!.Prize;
            if (prize.Trophies.IsEmpty) return false;
            var again = AtlasRooms.Generate(r, 2, order, 1, 2, 0, hero.Trophies);
            return again.Visit!.Prize.Trophies.Intersect(prize.Trophies).Any();
        });
        var pending = new List<SkillId>();
        for (int stage = 1; stage <= 2; stage++)
        {
            var room = atlas.Scout(random, order, hero.Trophies)!;
            var stake = atlas.Scout(random, order with { Peril = true }, hero.Trophies)!.Visit!;
            var pages = room.Visit!.Prize.Trophies;
            Assert.NotEmpty(pages);
            Assert.Equal(pages.ToArray(), stake.Prize.Trophies.ToArray());
            pending.AddRange(pages);
            Assert.Distinct(pending);
            atlas.Depart(room.Visit);
            var battle = Battle.Begin(hero, room);
            foreach (var foe in battle.Enemies) foe.Health = 0;
            atlas.Finish(battle, hero);
            Assert.Equal(pending, atlas.Cargo.Trophies);
            Assert.Empty(hero.Trophies);
        }
        if (lose)
        {
            var final = atlas.Scout(random, order, hero.Trophies)!;
            atlas.Depart(final.Visit!);
            atlas.Finish(Battle.Begin(hero, final) with { Life = 0 }, hero);
            Assert.Empty(hero.Trophies);
        }
        else
        {
            atlas.Extract(hero);
            Assert.True(hero.Trophies.SetEquals(pending));
        }
        Assert.Equal(pending, atlas.LastReturn!.Cargo.Trophies);
        Assert.Empty(atlas.Cargo.Trophies);
    }

    [Fact]
    public void OnlyAnEchoVictorCanEnterTheRefugeAndTheCampaignCannotBeReopened()
    {
        var early = EchoCheckpoint.Before(24);
        Assert.False(early.Play(new Decision.OpenAtlas()));
        Assert.Null(early.Atlas);
        var run = AtlasCheckpoint.Completed();
        Assert.False(run.Play(new Decision.Venture(District.Foundry, false)));
        Assert.True(run.Play(new Decision.OpenAtlas()));
        Assert.Equal(24, run.Cleared);
        Assert.Equal(24, run.Depth);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.False(run.OffersContracts);
        Assert.Equal(1, run.Atlas!.Rank);
        int count = run.History.Count;
        Assert.False(run.Play(new Decision.OpenAtlas()));
        Assert.False(run.Play(new Decision.Enter(Route.Boss)));
        Assert.False(run.Play(new Decision.Extract()));
        Assert.False(run.Play(new Decision.Venture(District.Heart, false)));
        Assert.False(run.Play(new Decision.Venture((District)99, false)));
        Assert.False(run.Play(new Decision.Carry(Keepsake.Bellows)));
        Assert.Equal(count, run.History.Count);
    }

    [Theory]
    [InlineData(District.Foundry)]
    [InlineData(District.Gardens)]
    [InlineData(District.Observatory)]
    public void ScoutingBothStakesPreservesTheEnemiesAndThreeBaseAffixes(District district)
    {
        var run = AtlasCheckpoint.Open();
        int history = run.History.Count;
        var venture = new Decision.Venture(district, false);
        var normal = run.Scout(venture)!;
        var risk = run.Scout(venture with { Peril = true })!;
        Assert.Equal(1, normal.Visit!.Stage);
        Assert.Equal(1, normal.Visit.Rank);
        Assert.Equal(normal.Enemies.Select(e => e.Kind), risk.Enemies.Select(e => e.Kind));
        Assert.Equal(normal.Hazards.Count + 1, risk.Hazards.Count);
        Assert.Equal(risk.Hazards.Count, risk.Hazards.Distinct().Count());
        var prize = normal.Visit.Prize;
        var more = risk.Visit!.Prize;
        Assert.True(more.Gold > prize.Gold && more.Shards > prize.Shards);
        Assert.Equal((prize.Gold, prize.Experience, prize.Shards, prize.HealPercent), Rewards.Guaranteed(normal));
        Assert.Equal((more.Gold, more.Experience, more.Shards, more.HealPercent), Rewards.Guaranteed(risk));
        Assert.Same(more, Rewards.Roll(new Dice(1), risk));
        var a = Assert.Single(prize.Drops);
        var b = Assert.Single(more.Drops);
        Assert.Equal(24, a.Level);
        Assert.Equal((a.Type, a.Weapon), (b.Type, b.Weapon));
        Assert.Equal(3, a.Affixes.Length);
        Assert.Equal(4, b.Affixes.Length);
        Assert.Equal(a.Affixes, b.Affixes.Take(3));
        Assert.Equal(history, run.History.Count);
        Assert.True(run.Play(venture));
        Assert.Equal(25, run.Depth);
        Assert.Equal(24, run.Cleared);
        static (EnemyKind, int, int, Defense, Trait, Move, int) Opening(Enemy e) =>
            (e.Kind, e.Health, e.Strength, e.Defense, e.Trait, e.Intent, e.Step);
        Assert.Equal(normal.Enemies.Select(Opening), run.Battle!.Enemies.Select(Opening));
        Assert.Equal(normal.Hazards, run.Battle.Room.Hazards);
        Assert.Equal(a.Affixes.ToArray(), run.Battle.Room.Visit!.Prize.Drops[0].Affixes.ToArray());
        Assert.False(run.Play(new Decision.Extract()));
    }

    [Fact]
    public void LaterCirclesScaleBothStakesWithoutRerollingEnemiesOrGear()
    {
        var random = new RunRandom(37);
        foreach (bool peril in new[] { false, true })
            foreach (int stage in new[] { 1, 2, Atlas.Stages })
            {
                var order = new Decision.Venture(District.Foundry, peril);
                Dungeon Scout(int rank, int seals = 0) => AtlasRooms.Generate(random, 1, order, rank, stage, 0, new HashSet<SkillId>(), seals);
                var first = Scout(1);
                foreach (int rank in new[] { 1, 2, 3 })
                    foreach (int seals in new[] { 0, 1, 2, 3 })
                    {
                        var later = Scout(rank, seals);
                        Assert.Equal(first.Hazards, later.Hazards);
                        Assert.Equal(first.Visit!.Prize.Drops[0].Affixes.ToArray(), later.Visit!.Prize.Drops[0].Affixes.ToArray());
                        Assert.Equal(first.Visit.Prize.Essences.ToArray(), later.Visit.Prize.Essences.ToArray());
                        Assert.Equal(first.Enemies.Select(e => e.Kind), later.Enemies.Select(e => e.Kind));
                        foreach (var (before, after) in first.Enemies.Zip(later.Enemies))
                        {
                            // Each displayed stat has already been rounded once, including the baseline.
                            int bonus = seals switch { 0 => 0, 1 => 5, 2 => 15, _ => 30 };
                            int power = rank == 3 ? 144 + bonus : rank == 2 ? 122 : 100;
                            int life = rank == 3 ? 170 + bonus : rank == 2 ? 132 : 100;
                            Assert.InRange(Math.Abs(100 * after.Strength - before.Strength * power), 0, (100 + power) / 2);
                            Assert.InRange(Math.Abs(100 * after.MaxHealth - before.MaxHealth * life), 0, (100 + life) / 2);
                        }
                    }
            }
    }

    [Fact]
    public void AlarmScalesTheNextEncounterNotThePrizeAndCountersContinuePastAByte()
    {
        var run = AtlasCheckpoint.Open();
        var order = new Decision.Venture(District.Foundry, false);
        var atlas = run.Atlas!;
        Assert.Equal(0, atlas.AlarmAfter(4));
        Assert.Equal(2, atlas.AlarmAfter(6));
        Assert.Equal(4, atlas.AlarmAfter(30));
        var random = new RunRandom(run.Seed);
        var ordinary = AtlasRooms.Generate(random, 256, order, 1, 1, 0, run.Hero.Trophies);
        var danger = AtlasRooms.Generate(random, 256, order, 1, 1, 4, run.Hero.Trophies);
        Assert.Equal(167, danger.Enemies[0].Strength);
        Assert.Equal(139, ordinary.Enemies[0].Strength);
        Assert.Equal(ordinary.Visit!.Prize.Drops[0].Affixes.ToArray(),
            danger.Visit!.Prize.Drops[0].Affixes.ToArray());
        var battle = Battle.Begin(run.Hero, danger with { Hazards = [Hazard.Miasma] });
        Assert.Equal(15, Assert.Single(battle.Wounds.Active).Power);
        var combat = new Combat(run.Hero, battle, run.Seed);
        var before = combat.Preview(Command.Flask)!.Next;
        Assert.Equal(1, before.Round);
        Assert.NotNull(new Combat(run.Hero, before, run.Seed).Preview(Command.Guard));
        Assert.Equal(0, atlas.CircleTurns);
    }

    [Fact]
    public void LosingAnExpeditionPreservesBankAndBuildAndLeavesTheDefeatInTheChronicle()
    {
        var run = AtlasCheckpoint.Open();
        var atlas = run.Atlas!;
        var order = new Decision.Venture(District.Foundry, false);
        Assert.True(run.Play(order));
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Extract()));
        var hero = run.Hero;
        var bank = (hero.Gold, hero.Shards, hero.Inventory.Bag.Count, hero.Path);
        Assert.True(run.Play(order));
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        var cargo = atlas.Cargo;
        int wins = run.Cleared;
        Assert.True(run.Play(order with { Peril = true }));
        AtlasCheckpoint.Lose(run);
        Assert.Equal(ReturnKind.Lost, atlas.LastReturn!.Kind);
        Assert.Equal(cargo, atlas.LastReturn.Cargo);
        Assert.Empty(atlas.Cargo.Drops);
        Assert.Equal(bank, (hero.Gold, hero.Shards, hero.Inventory.Bag.Count, hero.Path));
        Assert.Equal(hero.Stats().Life, hero.Health);
        Assert.Equal(Character.MaxFlasks, hero.Flasks);
        Assert.Equal(wins, run.Cleared);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(run.Depth, Assert.Single(atlas.Losses));
        int lost = run.Depth;
        Assert.True(run.Play(order));
        Assert.Equal(lost + 1, run.Depth);
        var review = new BattleReview(run, lost);
        Assert.NotNull(review.Defeat);
        Assert.Equal(0, review.Turns[^1].Result.Next.Life);
        Assert.Equal(2, review.Opening.Room.Visit!.Stage);
        Assert.True(review.Opening.Room.Visit.Peril);
        Assert.Equal(1, run.Battle!.Room.Visit!.Stage);
    }

    [Fact]
    public void RepeatingADistrictBanksItemsButNeverDuplicatesSealsOrKeepsakes()
    {
        var run = AtlasCheckpoint.Open();
        var atlas = run.Atlas!;
        int pages = run.Hero.Trophies.Count;
        int bag = run.Hero.Inventory.Bag.Count;
        AtlasCheckpoint.Conquer(run, District.Foundry);
        Assert.Equal(Keepsake.Bellows, atlas.LastReturn!.Unlocked);
        Assert.True(run.Play(new Decision.Carry(Keepsake.Bellows)));
        Assert.False(run.Play(new Decision.Carry(Keepsake.Bellows)));
        Assert.True(run.Play(new Decision.Carry(Keepsake.None)));
        Assert.False(run.Play(new Decision.Carry((Keepsake)999)));
        var prizes = atlas.Visits.TakeLast(3).SelectMany(v => v.Prize.Drops).ToArray();
        Assert.Equal(3, prizes.Count(i => i.Rarity == ItemRate.Rare));
        Assert.Equal(prizes, atlas.LastReturn.Cargo.Drops);
        Assert.Equal(prizes, run.Hero.Inventory.Bag.Skip(bag));
        pages += atlas.LastReturn.Cargo.Trophies.Length;
        Assert.Equal(pages, run.Hero.Trophies.Count);
        AtlasCheckpoint.Conquer(run, District.Foundry);
        Assert.Equal(Keepsake.None, atlas.LastReturn!.Unlocked);
        Assert.Equal(District.Foundry, Assert.Single(atlas.Seals));
        Assert.Equal(Keepsake.Bellows, Assert.Single(atlas.Unlocked));
        Assert.Equal(pages + atlas.LastReturn.Cargo.Trophies.Length, run.Hero.Trophies.Count);
        Assert.False(atlas.HeartOpen);
        Assert.Equal(0, atlas.Crowns);
    }

    [Fact]
    public void ThreeDifferentSealsOpenTheHeartWhichResetsOnlyTheCircle()
    {
        var build = ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker);
        var game = new Expedition(CharacterClassEnum.Warrior, 100, Strategy.Tactical, build);
        var run = game.Replay(AtlasCheckpoint.Open().History);
        var atlas = run.Atlas!;
        int turns = run.Turns;
        for (int circle = 1; circle <= 4; circle++)
        {
            Assert.Equal(Math.Min(circle, 3), atlas.Rank);
            Assert.False(atlas.HeartOpen);
            if (circle == Atlas.LastRank)
            {
                // Refit with rewards from the first two circles, keeping the chosen keepsake.
                var chosen = run.Hero.Keepsake;
                game.Refit();
                if (chosen != run.Hero.Keepsake) Assert.True(run.Play(new Decision.Carry(chosen)));
            }
            foreach (var district in new[] { District.Gardens, District.Observatory, District.Foundry })
            {
                var order = new Decision.Venture(district, false);
                var expected = AtlasRooms.Generate(new(run.Seed), atlas.Encounters + 1, order, atlas.Rank,
                    1, 0, run.Hero.Trophies, atlas.Seals.Count);
                static (int Life, int Power) Stats(Enemy enemy) => (enemy.MaxHealth, enemy.Strength);
                Assert.Equal(expected.Enemies.Select(Stats), run.Scout(order)!.Enemies.Select(Stats));
                AtlasCheckpoint.Conquer(run, district);
            }
            Assert.True(atlas.HeartOpen);
            Assert.Equal(run.Turns - turns, atlas.CircleTurns);
            var heart = run.Scout(new Decision.Venture(District.Heart, false))!;
            Assert.True(heart.Visit!.Final);
            Assert.False(heart.TwinGate);
            Assert.Equal(EnemyKind.Namesake, Assert.Single(heart.Enemies).Kind);
            int? previous = atlas.BestThird;
            AtlasCheckpoint.Conquer(run, District.Heart);
            Assert.Equal(ReturnKind.Crowned, atlas.LastReturn!.Kind);
            Assert.Equal(circle, atlas.Crowns);
            Assert.Equal(0, atlas.CircleTurns);
            Assert.Equal(circle >= 3, atlas.Complete);
            if (circle >= 3) Assert.Equal(Math.Min(previous ?? int.MaxValue, run.Turns - turns), atlas.BestThird);
            else Assert.Null(atlas.BestThird);
            Assert.Empty(atlas.Seals);
            Assert.Equal(4, atlas.Unlocked.Count);
            Assert.All(run.Hero.Trophies, id => Assert.Contains(id, Grimoire.All));
            Assert.True(run.Play(new Decision.Carry(circle % 2 == 1 ? Keepsake.Lens : Keepsake.Coin)));
            turns = run.Turns;
        }
    }

    [Fact]
    public void TheCrossroadsOnlyAllowSwitchingSetsContinuingOrBankingOnce()
    {
        var run = AtlasCheckpoint.Open();
        var venture = new Decision.Venture(District.Foundry, false);
        int gold = run.Hero.Gold, shards = run.Hero.Shards, bag = run.Hero.Inventory.Bag.Count;
        Assert.True(run.Play(venture));
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        var loot = run.Atlas!.Cargo;
        Assert.Single(loot.Drops);
        Assert.Equal((gold, shards, bag), (run.Hero.Gold, run.Hero.Shards, run.Hero.Inventory.Bag.Count));
        Assert.Equal(Math.Clamp(run.LastTurn!.Next.Round - 4, 0, 4), run.Atlas.Alarm);
        Assert.Equal(2, run.Scout(venture)!.Visit!.Stage);
        Assert.Null(run.Scout(venture with { District = District.Gardens }));
        int count = run.History.Count;
        Assert.False(run.Play(venture with { District = District.Gardens }));
        Assert.False(run.Play(new Decision.Rest()));
        Assert.False(run.Play(new Decision.Buy(0)));
        Assert.False(run.Play(new Decision.Unequip(Slot.Weapon1)));
        Assert.False(run.Play(new Decision.Enter(Route.Boss)));
        Assert.Equal(count, run.History.Count);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Extract()));
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal((gold + loot.Gold, shards + loot.Shards, bag + 1),
            (run.Hero.Gold, run.Hero.Shards, run.Hero.Inventory.Bag.Count));
        Assert.Same(loot.Drops[0], run.Hero.Inventory.Bag[^1]);
        Assert.Equal(Character.MaxFlasks, run.Hero.Flasks);
        Assert.Equal(run.Hero.Stats().Life, run.Hero.LifeAt(run.Hero.Stats().Life));
        Assert.Empty(run.Atlas.Cargo.Drops);
        Assert.Empty(run.Atlas.Seals);
        Assert.Equal(0, run.Atlas.Alarm);
        Assert.False(run.Play(new Decision.Extract()));
    }
}

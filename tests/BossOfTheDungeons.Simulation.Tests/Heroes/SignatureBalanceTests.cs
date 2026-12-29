namespace BossOfTheDungeons.Tests.Simulation;

public sealed class SignatureBalanceTests(ITestOutputHelper output)
{
    private static (EncounterTrial Plain, EncounterTrial Unique) Compare(BattleReview fight, Item item, int flaskPercent = 50)
    {
        // Only this review receives a hypothetical item. Both trials displace the same slots.
        var hero = fight.Hero;
        var inventory = hero.Inventory;
        var slot = inventory.PreferredSlot(item);
        EncounterTrial Wearing(Item candidate)
        {
            inventory.Backpack.Add(candidate);
            Assert.True(inventory.Equip(inventory.Bag.Count - 1, slot));
            return EncounterTrial.Play(hero, fight.Opening.Room, fight.Seed, flaskPercent);
        }
        var plain = Wearing(item with { Rarity = ItemRate.Rare, Unique = UniqueId.None });
        var stats = hero.Stats();
        var unique = Wearing(item);
        Assert.True(hero.Stats().Has(item.Unique));
        Assert.Equal(stats, hero.Stats() with { Uniques = UniqueId.None });
        return (plain, unique);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Rogue, Ascendancy.Breaker)]
    [InlineData(CharacterClassEnum.Thief, Ascendancy.Arsonist)]
    [InlineData(CharacterClassEnum.Ranger, Ascendancy.Falconer)]
    public void ASecondSourceOfTheSameWoundFreesTalentPoints(CharacterClassEnum kind, Ascendancy path)
    {
        var build = ClassBuilds.For(kind, path);
        var item = Uniques.For(path);
        int gates = 0, changed = 0, saved = 0, lost = 0, before = 0, gained = 0, dropped = 0;
        foreach (int seed in Enumerable.Range(7500, 16))
        {
            var run = new Expedition(kind, seed, Strategy.Tactical, build) { IgnoreUniques = true }
                .Play(training: Training.Path);
            for (int depth = Dungeon.CampaignDepth; depth <= run.Depth; depth += Dungeon.BossInterval)
            {
                var original = Compare(new BattleReview(run, depth), item);
                Assert.Equal(original.Plain, original.Unique);
                var copy = new BattleReview(run, depth);
                Reinvest(copy.Hero, build);
                var (plain, unique) = Compare(copy, item);
                gates++;
                if (plain != unique) changed++;
                if (!plain.Won && unique.Won) saved++;
                if (plain.Won && !unique.Won) lost++;
                if (original.Unique.Won) before++;
                if (!original.Unique.Won && unique.Won) gained++;
                if (original.Unique.Won && !unique.Won) dropped++;
            }
        }
        output.WriteLine($"{path} reallocated: power changed {changed}/{gates} (+{saved} -{lost}), " +
            $"wins wearing the item {before}→{before + gained - dropped} (+{gained} -{dropped})");
        Assert.True(changed > 0, path.ToString());
    }

    // Cover only the refund on the copy; preserve the original life fraction, gear and point budget.
    private static void Reinvest(Character hero, Build build)
    {
        if (build.Path == Ascendancy.Breaker)
        {
            Assert.True(hero.Has(Talent.Splinter));
            hero.Gold += hero.RefundCost;
            Assert.True(hero.Refund());
            foreach (var node in build.Priorities.Take(hero.Level))
                Assert.True(hero.Learn(node == Talent.Splinter ? Talent.Barb : node));
            Assert.Equal(0, hero.Points);
            return;
        }
        Assert.True(hero.Has(build.Path == Ascendancy.Arsonist ? Discipline.Fumes : Discipline.Talons));
        Discipline[] order = build.Path switch
        {
            Ascendancy.Arsonist => [Discipline.Torch, Discipline.Oil, Discipline.SmokeBlast, Discipline.Gleam],
            Ascendancy.Falconer => [Discipline.Kite, Discipline.Crosswind, Discipline.Swift, Discipline.Hunt],
            _ => throw new ArgumentOutOfRangeException(nameof(build))
        };
        hero.Gold += PathTalents.RefundPrice;
        Assert.True(hero.RefundPath());
        foreach (var node in order.Take(hero.GuardiansDefeated)) Assert.True(hero.Train(node));
        Assert.Equal(0, hero.PathPoints);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Ascendancy.Berserker)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Raider)]
    public void RevisitManaAndBasicAttacksWhenTheOriginalBuildPaysWithLife(CharacterClassEnum kind, Ascendancy path)
    {
        var build = ClassBuilds.For(kind, path);
        var item = Uniques.For(path);
        var runs = Enumerable.Range(6200, 32).Select(seed =>
            new Expedition(kind, seed, Strategy.Tactical, build) { IgnoreUniques = true }
                .Play(training: Training.Path)).ToArray();
        int baseline = 0;
        foreach (var (useMana, flaskPercent) in new[] { (false, 50), (true, 50), (false, 25), (true, 25) })
        {
            int changed = 0, gates = 0, plainWins = 0, uniqueWins = 0, saved = 0, lost = 0;
            foreach (var run in runs)
                for (int depth = Dungeon.CampaignDepth; depth <= run.Depth; depth += Dungeon.BossInterval)
                {
                    var fight = new BattleReview(run, depth);
                    if (useMana) Assert.True(fight.Hero.Unlink(Support.BloodPrice));
                    var (plain, unique) = Compare(fight, item, flaskPercent);
                    gates++;
                    if (plain != unique) changed++;
                    if (plain.Won) plainWins++;
                    if (unique.Won) uniqueWins++;
                    if (!plain.Won && unique.Won) saved++;
                    if (plain.Won && !unique.Won) lost++;
                }
            output.WriteLine($"{path} mana={useMana} flask={flaskPercent}: {changed}/{gates} changed, " +
                $"wins {plainWins}→{uniqueWins} (+{saved} -{lost})");
            if (!useMana && flaskPercent == 50) baseline = changed;
            if (useMana && flaskPercent == 25) Assert.True(changed > baseline);
        }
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
    public void CompleteWithoutUniquesAndMeasureOnlyTheSignaturePowerOnCopies(CharacterClassEnum kind)
    {
        foreach (var path in Talents.Paths(kind))
        {
            var item = Uniques.For(path);
            var build = ClassBuilds.For(kind, path);
            int campaign = 0, echo = 0, patrol = 0, breach = 0;
            int gates = 0, saved = 0, lost = 0, both = 0, plainTurns = 0, uniqueTurns = 0;
            int changed = 0, plainFlasks = 0, uniqueFlasks = 0;
            double plainLife = 0, uniqueLife = 0;
            foreach (int seed in Enumerable.Range(6000, 64))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, build) { IgnoreUniques = true }
                    .Play(training: Training.Path);
                Assert.DoesNotContain(run.Hero.Inventory.Equipped.Values, gear => gear.Unique != UniqueId.None);
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                for (int depth = Dungeon.CampaignDepth; depth <= run.Depth; depth += Dungeon.BossInterval)
                {
                    var (plain, unique) = Compare(new BattleReview(run, depth), item);
                    gates++;
                    if (plain != unique) changed++;
                    if (!plain.Won && unique.Won) saved++;
                    if (plain.Won && !unique.Won) lost++;
                    if (!plain.Won || !unique.Won) continue;
                    both++;
                    plainTurns += plain.Rounds;
                    uniqueTurns += unique.Rounds;
                    plainFlasks += plain.Flasks;
                    uniqueFlasks += unique.Flasks;
                    plainLife += plain.Life;
                    uniqueLife += unique.Life;
                }
                if (run.State != CampaignState.Completed) continue;
                echo++;
                if (AtlasCheckpoint.FirstCrown(run, false)) patrol++;
                if (AtlasCheckpoint.FirstCrown(run, true)) breach++;
            }
            Assert.True(echo > 0 && patrol > 0 && breach > 0,
                $"{path} without unique items: {campaign} campaigns, {echo} echoes, {patrol} patrols, {breach} breaches");
            Assert.True(both > 0, $"No matched wins with {item.Name}");
            output.WriteLine($"{path}: {campaign}/{echo}/{patrol}/{breach}; " +
                $"power +{saved} -{lost}/{gates}, rounds {plainTurns}→{uniqueTurns}/{both}, changed {changed}, " +
                $"flasks {plainFlasks}→{uniqueFlasks}, life {plainLife / both:F1}→{uniqueLife / both:F1}%");
        }
    }
}

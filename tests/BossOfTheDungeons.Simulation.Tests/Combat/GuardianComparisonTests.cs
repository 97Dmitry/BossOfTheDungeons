namespace BossOfTheDungeons.Tests.Simulation;

public sealed class GuardianComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void UnusedInterruptsLeaveRecordedGuardianOutcomesUnchanged(CharacterClassEnum heroClass)
    {
        // Keep loot, flasks, build and health fixed at the entrance to each fight.
        // An additional victory does not give the second strategy another test case.
        var runs = Enumerable.Range(600, 24).Select(seed =>
            new Expedition(heroClass, seed, Strategy.Tactical).Play()).ToArray();
        int uses = 0;
        for (int depth = Dungeon.BossInterval; depth <= Dungeon.FinalDepth; depth += Dungeon.BossInterval)
        {
            int fights = 0, wins = 0, saved = 0, lost = 0, spent = 0;
            foreach (var run in runs.Where(r => r.Depth >= depth))
            {
                var review = new BattleReview(run, depth);
                var control = review.Turns.LastOrDefault()?.Result.Next ?? review.Opening;
                var trial = Fight(review, null, interrupt: true);
                Assert.False(review.Opening.InterruptSpent);
                Assert.False(control.InterruptSpent);
                if (trial.InterruptSpent) spent++;
                else Assert.Equal((control.Won, control.Round, control.Life, control.Mana),
                    (trial.Won, trial.Round, trial.Life, trial.Mana));
                if (control.Won) wins++;
                if (trial.Won && !control.Won) saved++;
                if (!trial.Won && control.Won) lost++;
                fights++;
            }
            uses += spent;
            output.WriteLine($"{heroClass} {depth}: {fights} fights, {wins} → {wins + saved - lost} wins " +
                $"(+{saved} -{lost}), {spent} interrupts at {Battle.InterruptCost} mana");
        }
        Assert.True(uses > 0);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(400)]
    public void DefaultTargetingReproducesTheAssassinsRecordedTwinGuardianFight(int start)
    {
        var build = Build.For(Ascendancy.Assassin);
        var plan = new EchoPlan(Links: EchoPlan.For(build.Path).Links);
        var runs = Enumerable.Range(start, 32).Select(seed =>
            new Expedition(CharacterClassEnum.Shadow, seed, Strategy.Tactical, build).Play(plan)).ToArray();
        foreach (int depth in new[] { 20, 24 })
        {
            var fights = runs.Where(r => r.Depth >= depth).Select(r => new BattleReview(r, depth)).ToArray();
            Assert.NotEmpty(fights);
            foreach (var group in fights.GroupBy(f => string.Join("/", f.Opening.Enemies.Select(e => e.Kind))))
            {
                int won = 0, left = 0, right = 0, changed = 0, both = 0, missed = 0, triggered = 0;
                int onGuard = 0, manual = 0, spent = 0, saved = 0, lost = 0;
                foreach (var fight in group)
                {
                    var result = fight.Turns.LastOrDefault()?.Result.Next ?? fight.Opening;
                    var control = Fight(fight, null);
                    Assert.Equal((result.Life, result.Round, result.Won), (control.Life, control.Round, control.Won));
                    bool wonLeftFirst = Fight(fight, 0).Won, wonRightFirst = Fight(fight, 1).Won;
                    var interrupt = Fight(fight, null, true);
                    if (interrupt.InterruptSpent) spent++;
                    if (interrupt.Won && !control.Won) saved++;
                    if (!interrupt.Won && control.Won) lost++;
                    if (wonLeftFirst) left++;
                    if (wonRightFirst) right++;
                    if (wonLeftFirst != wonRightFirst) changed++;
                    if (result.Won) won++;
                    if (!result.Won && result.Enemies.All(e => e.Alive)) both++;
                    foreach (var turn in fight.Turns)
                    {
                        if (turn.Result.Events.Any(e => e.Kind == EventKind.ReactionMissed)) missed++;
                        if (turn.Result.Events.Any(e => e.Kind == EventKind.Reaction)) triggered++;
                    }
                    // Each review owns a hero, so moving Harvest cannot affect later comparisons.
                    Assert.True(fight.Hero.Unlink(Support.OnCritical));
                    if (Fight(fight, null).Won) manual++;
                    Assert.True(fight.Hero.Link(Support.OnGuard, SkillId.Harvest));
                    if (Fight(fight, null).Won) onGuard++;
                }
                output.WriteLine($"{depth} {group.Key}: {group.Count()} fights, {won} won, {left}/{right} fixed priorities ({changed} flips), " +
                    $"{both} deaths with both alive, Spark {triggered} fired / {missed} missed, guard/manual {onGuard}/{manual}, " +
                    $"interrupt {spent} used (+{saved} -{lost})");
            }
        }
    }

    private static Battle Fight(BattleReview fight, int? target, bool interrupt = false)
    {
        var battle = fight.Opening;
        while (!battle.Over)
        {
            var move = Expedition.Move(fight.Hero, battle, fight.Seed, Strategy.Tactical, target, interrupt);
            battle = new Combat(fight.Hero, battle, fight.Seed).Commit(move)!.Next;
        }
        return battle;
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Ascendancy.Berserker)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void HastePaysOnlyForEchoRoutesWithinTheDeadline(CharacterClassEnum heroClass, Ascendancy path)
    {
        var build = Build.For(path);
        var normal = new EchoPlan(Links: path == Ascendancy.Berserker ? null : EchoPlan.For(path).Links,
            Contract: ContractKind.Haste);
        var speed = normal with
        {
            Links = path switch
            {
                Ascendancy.Berserker => [(Support.Fan, SkillId.SteelStrike), (Support.Leech, SkillId.SteelStrike),
                (Support.Echo, SkillId.Sunder), (Support.Cull, SkillId.Sunder), (Support.OnKill, SkillId.Drain)],
                Ascendancy.Trickster => [(Support.Fan, SkillId.DoubleStrike), (Support.Rot, SkillId.DoubleStrike),
                (Support.OnKill, SkillId.Harvest), (Support.Thrift, SkillId.Harvest),
                (Support.Echo, SkillId.Plague), (Support.Cull, SkillId.Plague)],
                Ascendancy.Elementalist => [(Support.Echo, SkillId.FireBall), (Support.Cull, SkillId.FireBall),
                (Support.Brutality, SkillId.Storm), (Support.Thrift, SkillId.Storm), (Support.OnKill, SkillId.Lance)],
                _ => throw new ArgumentOutOfRangeException(nameof(path))
            }
        };
        var paired = normal with { HallLinks = speed.Links };
        foreach (var (name, plan) in new[] { ("normal", normal), ("area", speed), ("paired", paired),
                     ("paired with interrupt", paired with { Interrupt = true }) })
        {
            int signed = 0, earned = 0, wins = 0;
            List<int> lengths = [];
            foreach (int seed in Enumerable.Range(300, 16))
            {
                var bot = new Expedition(heroClass, seed, Strategy.Tactical, build);
                var run = bot.Play(plan);
                signed += run.History.OfType<Decision.Sign>().Count();
                earned += bot.RewardsEarned;
                if (run.State == CampaignState.Completed) wins++;
                for (int i = Dungeon.CampaignDepth; i + EchoContract.Rooms <= run.Cleared; i += Dungeon.BossInterval)
                    lengths.Add(bot.BattleTimes.Skip(i).Take(EchoContract.Rooms).Sum());
            }
            Assert.Equal(earned, lengths.Count(n => n <= EchoContract.TurnLimit * Initiative.Tick));
            output.WriteLine($"{path} {name}: {earned}/{signed}, {wins} clears; " +
                $"time: {string.Join(", ", lengths.GroupBy(n => n).OrderBy(g => g.Key).Select(g => $"{g.Key}×{g.Count()}"))}");
        }
    }
}

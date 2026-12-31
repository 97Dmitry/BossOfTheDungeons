namespace BossOfTheDungeons.Tests.Simulation;

public sealed class CryptBalanceTests(ITestOutputHelper output)
{
    private sealed record Result(bool Won, bool Gate, int Ticks, int Wounds);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CryptBattlesTakeMoreTicksThanTreasuryBattlesAcrossMatchedStarts(bool tactical)
    {
        var strategy = tactical ? Strategy.Tactical : Strategy.Equipped;
        var groups = new List<(Result Hall, Result Crypt)>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            int before = groups.Count;
            foreach (int seed in Enumerable.Range(81000, 64))
            {
                var ready = CryptCheckpoint.Before(6, kind, seed, bargain: true);
                if (ready.State != CampaignState.Camp || !ready.SecretUnlocked) continue;
                CryptCheckpoint.Prepare(ready);
                Result Attempt(Route route)
                {
                    var run = ready.Restart();
                    foreach (var action in ready.History) Assert.True(run.Play(action));
                    int start = run.ElapsedTicks;
                    int health = run.Hero.Health;
                    CryptCheckpoint.Fight(run, route, strategy);
                    bool won = run.Cleared == Dungeon.SecretDepth;
                    int duration = run.ElapsedTicks - start;
                    int wounds = health - run.Hero.Health;
                    Assert.Equal(route, run.Encounters[^1].Room.Route);
                    if (won)
                    {
                        Assert.Equal(7, run.Depth);
                        Assert.DoesNotContain(Route.Secret, run.Routes);
                        CryptCheckpoint.Prepare(run);
                        CryptCheckpoint.Fight(run, Route.Treasury);
                        if (run.State == CampaignState.Camp)
                        {
                            Assert.Equal(Route.Boss, Assert.Single(run.Routes));
                            CryptCheckpoint.Prepare(run);
                            CryptCheckpoint.Fight(run, Route.Boss);
                        }
                    }
                    return new(won, run.Cleared == 8, duration, wounds);
                }
                groups.Add((Attempt(Route.Treasury), Attempt(Route.Secret)));
            }
            Assert.True(groups.Count > before);
            Report(kind.ToString(), groups.Skip(before).ToArray());
        }
        Report("All", groups.ToArray());
        Assert.Contains(groups, p => p.Crypt.Won);
        Assert.True(groups.Sum(p => p.Crypt.Ticks) > groups.Sum(p => p.Hall.Ticks));
    }

    private void Report(string name, (Result Hall, Result Crypt)[] pairs)
    {
        foreach (bool secret in new[] { false, true })
        {
            var rows = pairs.Select(p => secret ? p.Crypt : p.Hall).ToArray();
            output.WriteLine($"{name} crypt={secret} pairs={rows.Length} won={rows.Count(r => r.Won)} " +
                $"gate={rows.Count(r => r.Gate)} ticks={rows.Average(r => r.Ticks):F2} hpLost={rows.Average(r => r.Wounds):F2}");
        }
    }
}

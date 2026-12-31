using static BossOfTheDungeons.Tests.Simulation.PartyTactics;
using static BossOfTheDungeons.Tests.Simulation.PartyRelease;

namespace BossOfTheDungeons.Tests.Simulation;

// Matched starts. Until the first allocation each sibling buys the same gear,
// spells and talents. Later opportunities depend on survival and actual income.
public sealed class PrayerComparisonTests(ITestOutputHelper output)
{
    private enum Spend { Prayer, Equipment, Savings }

    // The third party is all warriors. Sample a mage in that solo slot to
    // avoid counting the first party's warrior twice on every seed.
    private static readonly CharacterClassEnum[] Solo =
        [CharacterClassEnum.Warrior, CharacterClassEnum.Rogue, CharacterClassEnum.Mage, CharacterClassEnum.Paladin];

    private sealed class Result
    {
        public int Camps, Allocations, Bought, Triggered, Returns, RepeatLosses, Crowns;
        public int Spent;
        public (int Depth, int Seat, int Gold)? First;
    }

    private sealed class Sample
    {
        private readonly Campaign? _solo;
        private readonly PartyCampaign? _party;
        private readonly Build[] _builds;
        private readonly Prayer _prayer;
        private readonly Spend _spend;
        private readonly Result _result = new();
        private readonly int[] _held;
        private readonly int _price;
        private int? _payer;
        private IReadOnlyList<Character> Heroes { get; }
        private IEnumerable<int> Living => Enumerable.Range(0, Heroes.Count).Where(i => Heroes[i].Alive);
        private CampaignState State => _solo?.State ?? _party!.State;
        private int Cleared => _solo?.Cleared ?? _party!.Cleared;
        private int Depth => _solo?.Depth ?? _party!.Depth;
        private Atlas? Map => _solo == null ? _party!.Atlas : _solo.Atlas;
        private int RestPrice => _solo?.RestPrice ?? _party!.RestPrice;
        private Shop ShopAt(int seat) => _solo?.Shop ?? _party!.Shops[seat];

        public Sample(int team, int size, int seed, Prayer prayer, Spend spend)
        {
            _spend = spend;
            _prayer = prayer;
            _price = Prayers.Price(prayer);
            _held = new int[size];
            if (size == 1)
            {
                _solo = Campaign.Start("Отряд 1", Solo[team], seed);
                Heroes = [_solo.Hero];
            }
            else
            {
                _party = Start(team, size, seed);
                Heroes = _party.Heroes;
            }
            _builds = Heroes.Select(h => Plan(h.Class)).ToArray();
        }

        private void Personal(int seat, Decision decision)
        {
            bool accepted = _solo?.Play(decision) ?? _party!.Play(seat, new PartyDecision.Personal(seat, decision));
            if (!accepted) throw new InvalidOperationException($"{_prayer}/{_spend} {Depth}/{seat} {decision}");
        }

        private int Free(int seat) => Heroes[seat].Gold - _held[seat];

        private void Prepare()
        {
            bool compare = Cleared > Dungeon.CampaignDepth;
            foreach (int i in Living)
            {
                var hero = Heroes[i];
                var build = _builds[i];
                Train(hero, build, Cleared, d => Personal(i, d));
                int reserve = Shop.SkillPrice * build.Skills.Count(id => !hero.Knows(id));
                if (hero.Health * 4 < hero.Stats().Life * 3 && Free(i) >= reserve + RestPrice)
                    Personal(i, new Decision.Rest());
                if (hero.Keepsake == Keepsake.None && Map?.Unlocked.Contains(Keepsake.Lens) == true)
                    Personal(i, new Decision.Carry(Keepsake.Lens));
                if (!compare) Refit(hero, ShopAt(i), Cleared, reserve, true, d => Personal(i, d));
            }
            if (!compare) return;

            _result.Camps++;
            int buyer = Living.MaxBy(Free);
            bool allocate = Free(buyer) >= _price;
            if (allocate)
            {
                _result.First ??= (Depth, buyer, Free(buyer));
                _result.Allocations++;
                if (_spend == Spend.Prayer)
                {
                    Assert.True(ShopAt(buyer).Available(_prayer));
                    Personal(buyer, new Decision.BuyPrayer(_prayer));
                    _result.Bought++;
                    _result.Spent += _price;
                    _payer = buyer;
                }
                else _held[buyer] += _price;
            }

            // Do not force a bad purchase just to exhaust the equipment budget.
            // Unspent gold stays reserved and cannot pay for other actions.
            foreach (int i in Living)
            {
                var hero = Heroes[i];
                int budget = _spend == Spend.Equipment ? _held[i] : 0;
                int spent = Refit(hero, ShopAt(i), Cleared, hero.Gold - budget, true, d => Personal(i, d));
                Assert.InRange(spent, 0, budget);
                _held[i] -= spent;
                _result.Spent += spent;
            }
        }

        private bool StartAndResolve(Decision entry, bool retry)
        {
            var action = _payer == null ? entry : entry.WithPrayer(_prayer);
            bool guard = retry;
            if (_solo is { } solo)
            {
                Assert.True(solo.Play(action));
                while (solo.Battle is { } battle)
                {
                    var move = guard ? Command.Guard : Expedition.Move(solo.Hero, battle, solo.Seed,
                        Strategy.Tactical, interrupt: true, empower: true);
                    guard = false;
                    Assert.True(solo.Play(new Decision.Act(move)));
                }
                return solo.LastReturned;
            }

            var run = _party!;
            Assert.True(run.Play(run.Leader, new PartyDecision.Propose(run.Leader, action, _payer)));
            var proposal = run.Pending!;
            foreach (int seat in proposal.Required)
                Assert.True(run.Play(seat, new PartyDecision.Confirm(seat, proposal.Number)));
            while (run.Battle is { } fight)
            {
                var move = guard ? new PartyDecision.Act(fight.ActiveSeat!.Value, Command.Guard) : Move(fight);
                guard = false;
                Assert.True(run.Play(move.Seat, move));
            }
            return run.LastReturned;
        }

        public Result Measure()
        {
            while (State != CampaignState.Fallen && Map?.Complete != true && Map?.Losses.Count is null or 0)
            {
                if (State == CampaignState.Camp) Prepare();
                var action = Entry(State, Depth, Map);
                int before = Cleared;
                bool returned = StartAndResolve(action, retry: false);
                _payer = null;
                if (action is not Decision.Encounter || !returned) continue;

                // One different opening following a return, with the same map,
                // no shopping, no second prayer and no extra attempt on defeat.
                Assert.Equal(before, Cleared);
                Assert.False(StartAndResolve(action, retry: true));
                if (before == Cleared) _result.RepeatLosses++;
            }
            _result.Crowns = Map?.Crowns ?? 0;
            _result.Returns = _solo?.Returns ?? _party!.Returns;
            _result.Triggered = _solo?.PrayersTriggered ?? _party!.PrayersTriggered;
            Assert.InRange(_result.Triggered, 0, _result.Bought);
            Assert.InRange(_result.RepeatLosses, 0, _result.Returns);
            if (_prayer == Prayer.Return) Assert.Equal(_result.Returns, _result.Triggered);
            Assert.All(Heroes, hero => Assert.Equal(0, hero.Count(_prayer)));
            return _result;
        }
    }

    [Fact]
    public void SoloHeroesCanAffordEachPrayerAndWinThreeCrownsWithoutPrayer() => Compare(1);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PartiesCanAffordEachPrayerAndWinThreeCrownsWithoutPrayer(int size) => Compare(size);

    private void Compare(int size)
    {
        int thirdCrownsWithoutPrayer = 0;
        foreach (Prayer prayer in Prayers.All)
        {
            var cases = from team in Enumerable.Range(0, Teams.Length)
                        from seed in Enumerable.Range(79500, 8)
                        select (team, seed);
            var results = cases.AsParallel().WithDegreeOfParallelism(Math.Min(4, Environment.ProcessorCount))
                .Select(c => Enum.GetValues<Spend>().ToDictionary(arm => arm, arm =>
                    new Sample(c.team, size, c.seed, prayer, arm).Measure())).ToArray();
            Assert.Equal(32, results.Length);
            Assert.All(results, arms => Assert.Single(arms.Values.Select(r => r.First).Distinct()));
            foreach (Spend spend in Enum.GetValues<Spend>())
            {
                var rows = results.Select(r => r[spend]).ToArray();
                output.WriteLine($"{size} {prayer} {spend} " +
                    $"budget {rows.Sum(r => r.Allocations)}/{rows.Sum(r => r.Camps)} " +
                    $"spent {rows.Sum(r => r.Spent)} bought {rows.Count(r => r.Bought > 0)}/{rows.Sum(r => r.Bought)} " +
                    $"trigger {rows.Sum(r => r.Triggered)} wasted {rows.Sum(r => r.Bought - r.Triggered)} " +
                    $"repeated {rows.Sum(r => r.RepeatLosses)} first {rows.Count(r => r.Crowns > 0)} " +
                    $"third {rows.Count(r => r.Crowns == Atlas.LastRank)}");
                if (spend == Spend.Prayer)
                    Assert.True(rows.Sum(r => r.Bought) > 0);
                else
                    thirdCrownsWithoutPrayer += rows.Count(r => r.Crowns == Atlas.LastRank);
            }
        }
        Assert.True(thirdCrownsWithoutPrayer > 0, $"No team of size {size} won three crowns without a prayer.");
    }
}

using static BossOfTheDungeons.Domain.Abilities.SkillId;
using static BossOfTheDungeons.Tests.Simulation.AtlasVoyages;

namespace BossOfTheDungeons.Tests.Simulation;

// A drop may come from any defeated enemy. Never select seeds by looking at prospective loot.
public sealed class FoundBuildTests(ITestOutputHelper output)
{
    private enum Bar { Empty, Sanctuary, Filch, Hook, Page, Linked, Rebuilt, Bulwark }
    private sealed class RouteResult
    {
        public int Started, Spent, Echo, Crown;
        private int _users, _delay, _triggers, _wait;

        // Count battles, not turns. Include deaths and repeat visits in the Atlas.
        public void Observe(Campaign run, int foundAt, SkillId? skill, UniqueId jewel)
        {
            var replay = run.Restart();
            int room = 0;
            bool used = false;
            foreach (var action in run.History)
            {
                if (action is Decision.Enter or Decision.Venture) room++;
                Assert.True(replay.Play(action));
                if (room <= foundAt || action is not Decision.Act act) continue;
                var events = replay.LastTurn!.Events;
                if (!used && (act.Command.Skill == skill || events.Any(e => e.Kind == EventKind.Reaction && e.Skill == skill)))
                {
                    used = true;
                    _users++;
                    _delay += room - foundAt;
                }
                if (!events.Any(e => Triggered(e, jewel))) continue;
                _triggers++;
                _wait += room - foundAt;
                break;
            }
        }

        public override string ToString() => $"paid {Spent} in {Started}, Echo {Echo}, Breach {Crown}, " +
            $"first cast {_users} after {_delay} battles total, first effect {_triggers} after {_wait} battles total";
    }

    private sealed record Fight(EncounterTrial Result, List<(int Round, Command Action)> Actions, int Casts, int Exchanges);

    private sealed class Comparison
    {
        public int Count, Wins, Changed, Gained, Lost, Decisions, Casts, Exchanges;
        public string? Example, Price;

        // A flask matters even when both heroes win. Prefer an actual reversal;
        // only compare speed when neither life nor remaining flasks got worse.
        private static int Advantage(EncounterTrial a, EncounterTrial b) => !a.Won ? 0 :
            !b.Won ? 3 : a.Flasks < b.Flasks ? 2 :
            a.Flasks == b.Flasks && a.Rounds < b.Rounds && a.Life >= b.Life ? 1 : 0;
        private int _gain, _cost;

        public void Record(Campaign camp, Fight before, Fight after)
        {
            Count++;
            if (after.Result.Won) Wins++;
            if (before.Result != after.Result) Changed++;
            if (!before.Result.Won && after.Result.Won) Gained++;
            if (before.Result.Won && !after.Result.Won) Lost++;
            Casts += after.Casts;
            Exchanges += after.Exchanges;
            foreach (var (a, b) in before.Actions.Zip(after.Actions))
            {
                if (a.Action == b.Action) continue;
                if (a.Action != Command.Flask && b.Action != Command.Flask)
                {
                    Decisions++;
                    static string Result(EncounterTrial r) => r.Won ? $"{r.Rounds}r/{r.Flasks}f" : "death";
                    string Describe() => $"{camp.Seed}/{camp.Cleared + 1}/{a.Round} " +
                        $"{a.Action.Kind}:{a.Action.Skill}:{a.Action.Target}→{b.Action.Kind}:{b.Action.Skill}:{b.Action.Target} " +
                        $"{Result(before.Result)}→{Result(after.Result)}";
                    int gain = Advantage(after.Result, before.Result);
                    int cost = Advantage(before.Result, after.Result);
                    if (gain > _gain) (Example, _gain) = (Describe(), gain);
                    if (cost > _cost) (Price, _cost) = (Describe(), cost);
                }
                break;
            }
        }

        public override string ToString() => $"{Wins}/{Count} wins +{Gained} -{Lost}, {Changed} changed, " +
            $"{Decisions} decisions, {Casts} casts, {Exchanges} triggers; better {Example}; lost {Price}";
    }

    [Theory]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    [InlineData(CharacterClassEnum.Thief, Ascendancy.Arsonist)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.ShadowMage, Ascendancy.Alchemist)]
    public void FoundPagesAndJewelryChangeDecisionsAgainstTheSameOpponents(CharacterClassEnum kind, Ascendancy path)
    {
        bool fire = kind is CharacterClassEnum.Mage or CharacterClassEnum.Thief;
        // Distill Venom must be found, selected by the bot and used on a
        // target with two poison doses. Keep a wider contiguous cohort for
        // both poison builds, including all runs without the drop.
        int starts = fire ? 256 : 1024;
        var page = fire ? EmberWard : DistillVenom;
        var item = Uniques.Get(fire ? UniqueId.EmberRing : UniqueId.TwinFangs);
        Bar[] purchases = fire ? [Bar.Sanctuary] : [Bar.Filch, Bar.Hook];
        Bar[] options = [Bar.Empty, .. purchases, Bar.Page, Bar.Linked, Bar.Rebuilt];
        var stats = options.ToDictionary(id => id, _ => new Comparison());
        var againstShop = purchases.ToDictionary(id => id, _ => new Comparison());
        var afterRefund = purchases.ToDictionary(id => id, _ => new Comparison());
        var routes = options.ToDictionary(id => id, _ => new RouteResult());
        var equipped = new RouteResult();
        var special = new Comparison();
        var jewel = new Comparison();
        var bulwark = new Comparison();
        var burns = new List<int>();
        var pages = new List<int>();
        var jewels = new List<int>();
        int skipped = 0, carried = 0, oldCrowns = 0, newCrowns = 0;
        var build = ClassBuilds.For(kind, path);
        if (path == Ascendancy.Arsonist)
            build = build with
            {
                Skills = [Filch, Smoke, FireBall],
                Links = [.. build.Links[..^1], (Support.Rot, FireBall)]
            };
        var linked = build with
        {
            Links = [.. build.Links.Select(link => link.Support is Support.OnGuard or Support.Thrift
                ? (link.Support, page) : link)]
        };
        var rebuilt = linked with
        {
            Priorities = [.. build.Priorities[..8], Talent.Reflex, Talent.Preparation, Talent.ReflexWard, Talent.Rejoinder,
                .. build.Priorities[12..]]
        };
        Build Plan(Bar bar) => bar switch { Bar.Rebuilt => rebuilt, Bar.Linked => linked, _ => build };
        foreach (int seed in Enumerable.Range(43000, starts))
        {
            var source = new Expedition(kind, seed, Strategy.Tactical, build) { IgnoreUniques = true }
                .Play(training: Training.Path);
            if (!source.Hero.Knows(page) && !source.Hero.Inventory.Bag.Contains(item)) continue;
            var camp = source.Restart();
            bool gotPage = false, gotJewel = false, tried = false, wore = false;
            foreach (var step in source.History)
            {
                if (step is Decision.Enter enter) CompareAt(camp.Scout(enter.Route));
                Assert.True(camp.Play(step));
                if (step is not Decision.Act || camp.Battle != null) continue;
                if (!gotPage && camp.Hero.Knows(page))
                {
                    gotPage = true;
                    pages.Add(camp.Cleared);
                }
                if (!gotJewel && camp.Hero.Inventory.Bag.Contains(item))
                {
                    gotJewel = true;
                    jewels.Add(camp.Cleared);
                }
            }
            if (camp.State != CampaignState.Completed) continue;
            Assert.True(camp.Play(new Decision.OpenAtlas()));
            CompareAt(camp.Scout(new Decision.Venture(District.Foundry, true))!);
            if (!gotJewel) continue;
            carried++;
            if (AtlasCheckpoint.PlayFirstCircle(Copy(camp), true)) oldCrowns++;
            Equip(camp, item);
            if (AtlasCheckpoint.PlayFirstCircle(camp, true)) newCrowns++;

            void CompareAt(Dungeon room)
            {
                if (gotJewel)
                {
                    if (!wore)
                    {
                        wore = true;
                        Continue(camp, Bar.Empty, equipped, build, page, jewels[^1], item);
                    }
                    var old = Trace(camp.Hero, room, seed, page, item.Unique);
                    var copy = Copy(camp);
                    var slot = Equip(copy, item);
                    var full = Trace(copy.Hero, room, seed, page, item.Unique);
                    var inventory = copy.Hero.Inventory;
                    inventory.Backpack.Add(item with { Unique = UniqueId.None, Rarity = ItemRate.Rare });
                    Assert.True(inventory.Equip(inventory.Bag.Count - 1, slot));
                    var plain = Trace(copy.Hero, room, seed, page, item.Unique);
                    jewel.Record(camp, old, full);
                    special.Record(camp, plain, full);
                }
                if (!gotPage || camp.Hero.SkillSlots < 4) return;
                if (!tried)
                {
                    // Only the first playable camp. No free grants or retrying a failed purchase.
                    tried = true;
                    foreach (var bar in options)
                        Continue(camp, bar, routes[bar], Plan(bar), page, pages[^1]);
                }
                if (camp.Hero.Gold < purchases.Length * Shop.SkillPrice + camp.Hero.RefundCost)
                {
                    skipped++;
                    return;
                }
                Fight Matched(Bar bar)
                {
                    var copy = Copy(camp);
                    foreach (var purchase in purchases) Assert.True(copy.Play(new Decision.BuySkill(SkillFor(purchase, page))));
                    Apply(copy, bar, Plan(bar), page, refund: true);
                    Assert.Equal(camp.Hero.Gold - purchases.Length * Shop.SkillPrice - camp.Hero.RefundCost, copy.Hero.Gold);
                    return Trace(copy.Hero, room, seed, bar == Bar.Empty ? null : SkillFor(bar, page), UniqueId.None,
                        fire && bar == Bar.Page && copy.Hero.Knows(Bulwark) ? burns : null);
                }
                var fights = options.ToDictionary(id => id, Matched);
                foreach (var bar in options) stats[bar].Record(camp, fights[Bar.Empty], fights[bar]);
                foreach (var id in purchases)
                {
                    againstShop[id].Record(camp, fights[id], fights[Bar.Page]);
                    afterRefund[id].Record(camp, fights[id], fights[Bar.Rebuilt]);
                }
                if (fire && camp.Hero.Knows(Bulwark)) bulwark.Record(camp, Matched(Bar.Bulwark), fights[Bar.Page]);
            }
        }
        string Timing(List<int> depths) => $"{depths.Count}/{starts} on {depths.Sum()} floor total";
        output.WriteLine($"Finds {path}: {page} {Timing(pages)}, {item.Unique} {Timing(jewels)}; skipped {skipped} rooms");
        foreach (var (bar, result) in routes)
            output.WriteLine($"{path} {bar}: {stats[bar]}; {result}");
        foreach (var (bar, comparison) in againstShop) output.WriteLine($"{path} {bar}→{page}: {comparison}");
        foreach (var (bar, comparison) in afterRefund) output.WriteLine($"{path} {bar}→Rebuilt: {comparison}");
        if (fire)
            output.WriteLine($"{path} Bulwark→{page}: {bulwark}; burns {burns.Count} " +
                $"{burns.DefaultIfEmpty().Min()}–{burns.DefaultIfEmpty().Max()}");
        output.WriteLine($"{path} {item.Unique}: {jewel}; Breach {oldCrowns}→{newCrowns}/{carried}; property: {special}");
        output.WriteLine($"{path} equipped {item.Unique}: {equipped}");
        Assert.True(stats[Bar.Rebuilt].Exchanges > 0);
        Assert.True(stats[Bar.Page].Exchanges > 0 && stats[Bar.Page].Decisions > 0,
            $"{path}, {page}, {starts} starts: {stats[Bar.Page]}");
        Assert.Contains(afterRefund.Values, c => c.Example != null && c.Price != null);
        Assert.True(jewel.Example != null && jewel.Price != null);
        Assert.True(special.Exchanges > 0 && special.Decisions > 0);
    }

    private static Slot Equip(Campaign run, Item item)
    {
        var inventory = run.Hero.Inventory;
        var slot = inventory.PreferredSlot(item);
        Assert.True(run.Play(new Decision.Equip(inventory.Backpack.IndexOf(item), slot)));
        return slot;
    }

    private static SkillId SkillFor(Bar bar, SkillId page) => bar switch
    {
        Bar.Sanctuary => SkillId.Sanctuary,
        Bar.Filch => Filch,
        Bar.Hook => Hook,
        Bar.Bulwark => Bulwark,
        Bar.Page or Bar.Linked or Bar.Rebuilt => page,
        _ => throw new ArgumentOutOfRangeException(nameof(bar))
    };

    private static void Apply(Campaign camp, Bar bar, Build build, SkillId page, bool refund)
    {
        if (refund)
        {
            Assert.True(camp.Play(new Decision.Refund()));
            foreach (var talent in build.Priorities.Take(camp.Hero.Level)) Assert.True(camp.Play(new Decision.Learn(talent)));
        }
        if (bar != Bar.Empty) Assert.True(camp.Play(new Decision.SetSkill(3, SkillFor(bar, page))));
        if (bar is not (Bar.Linked or Bar.Rebuilt)) return;
        Assert.True(camp.Play(new Decision.Link(Support.Thrift, page)));
        Assert.True(camp.Play(new Decision.Link(Support.OnGuard, page)));
    }

    private static void Continue(Campaign camp, Bar bar, RouteResult total, Build build, SkillId page,
        int foundAt, Item? jewel = null)
    {
        var game = new Expedition(camp.Hero.Class, camp.Seed, Strategy.Tactical, build)
        {
            IgnoreUniques = true,
            KeptJewel = jewel?.Unique ?? UniqueId.None
        };
        var run = game.Replay(camp.History);
        if (bar == Bar.Rebuilt && run.Hero.Gold < run.Hero.RefundCost) return;
        if (bar is Bar.Filch or Bar.Hook or Bar.Sanctuary && !run.Play(new Decision.BuySkill(SkillFor(bar, page)))) return;
        if (jewel != null) Equip(run, jewel);
        Apply(run, bar, build, page, refund: bar == Bar.Rebuilt);
        total.Started++;
        total.Spent += camp.Hero.Gold - run.Hero.Gold;
        if (run.Atlas == null) game.Play(training: Training.Path);
        if (run.State == CampaignState.Completed) Assert.True(run.Play(new Decision.OpenAtlas()));
        if (run.Atlas != null)
        {
            total.Echo++;
            if (AtlasCheckpoint.PlayFirstCircle(run, true)) total.Crown++;
        }
        if (jewel != null) Assert.Contains(jewel, run.Hero.Inventory.Equipped.Values);
        if (bar != Bar.Empty || jewel != null)
            total.Observe(run, foundAt, bar == Bar.Empty ? null : SkillFor(bar, page), game.KeptJewel);
    }

    private static bool Triggered(BattleEvent e, UniqueId item) => item switch
    {
        UniqueId.EmberRing => e.Kind == EventKind.Extend && e.Status == Status.Burn,
        UniqueId.TwinFangs => e.Kind == EventKind.CopiedPoison,
        _ => e.Kind == EventKind.WoundSpent
    };

    private static Fight Trace(Character hero, Dungeon room, int seed, SkillId? skill, UniqueId item, List<int>? burns = null)
    {
        var actions = new List<(int, Command)>();
        int casts = 0, exchanges = 0;
        var result = EncounterTrial.Play(hero, room, seed, observe: (battle, move, turn) =>
        {
            actions.Add((battle.Round, move));
            if (move.Skill == skill || turn.Events.Any(e => e.Kind == EventKind.Reaction && e.Skill == skill)) casts++;
            foreach (var e in turn.Events)
            {
                if (e.Kind == EventKind.WoundSpent && e.Status == Status.Burn && burns != null)
                    burns.Add(battle.Enemies[e.Subject].Effects.Active.Single(w => w.Kind == Status.Burn).Power);
                if (Triggered(e, item)) exchanges++;
            }
        });
        return new(result, actions, casts, exchanges);
    }
}

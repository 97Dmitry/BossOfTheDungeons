namespace BossOfTheDungeons.Tests.Simulation;

// Paired encounters, not a campaign. Start every arm from the same earned characters.
public sealed class PartyBattleComparisonTests(ITestOutputHelper output)
{
    private enum Arm { Original, Scaled, Challenge, Bandage, Both }
    private static readonly int[] Depths = [5, 9, 16, 20, 24, 25, 26];
    private const int First = 79100;
    private const int Count = 8;

    private sealed record Result(bool Won, int Ticks, int Fallen, int BeforeAny, int BeforeOwn, int[] Hits,
        int Bandages, int Healed, int Waves, int Stopped, int Interrupts, int Missed, int Collapses);

    private static Campaign Veteran(CharacterClassEnum kind, Ascendancy path, int seed)
    {
        var sample = new AtlasSample(kind, path, BuildPairs.Tactical(kind, path).A, seed);
        var source = sample.Start().Play(training: Training.Path);
        Assert.Equal(CampaignState.Completed, source.State);
        return source;
    }

    private static Character Prepare(Campaign source, int depth, Arm arm)
    {
        var copy = source.Restart();
        foreach (var decision in source.History)
        {
            if (decision is Decision.Enter && copy.Depth == depth) break;
            Assert.True(copy.Play(decision));
        }
        var hero = copy.Hero;
        hero.InParty = true;
        if (hero.ActiveSet.Aura != Aura.None) Assert.True(hero.Attune(Aura.None));
        if (hero.Class == CharacterClassEnum.Warrior && arm is Arm.Challenge or Arm.Both)
            Assert.True(hero.Attune(Aura.Challenge));
        if (hero.Class == CharacterClassEnum.Mage && arm is Arm.Bandage or Arm.Both)
        {
            hero.Study(SkillId.Bandage);
            Assert.True(hero.SetSkill(Math.Min(hero.Skills.Count, hero.SkillSlots - 1), SkillId.Bandage));
        }
        return hero;
    }

    private static Dungeon Room(int depth, int seed)
    {
        var random = new RunRandom(seed);
        if (depth <= Dungeon.FinalDepth)
            return Dungeon.Generate(random, depth, depth < 16 ? Route.Altar : Route.Boss, tactical: true);
        return AtlasRooms.Generate(random, depth - 24, new Decision.Venture(District.Gardens, true),
            1, depth - 24, 0, new HashSet<SkillId>(), tactical: true);
    }

    private static PartyCommand Choose(PartyBattle party, int[] life)
    {
        int seat = party.ActiveSeat!.Value;
        var member = party.Members[seat];
        var hero = party.Heroes[seat];
        bool Can(Command action) => party.Blocked(new(seat, action)) == null;
        if (member.Life * 2 <= life[seat] && Can(Command.Flask)) return new(seat, Command.Flask);
        int wait = Initiative.Wait(member.HeroReadiness - Initiative.Threshold, Initiative.Rate(member.HeroInitiative));
        if (member.NextWave is int tick && tick * Initiative.Tick - party.Time < wait && Can(Command.Guard))
            return new(seat, Command.Guard);
        if (hero.Skills.Contains(SkillId.Bandage))
        {
            foreach (int i in Enumerable.Range(0, party.Members.Count).OrderBy(i => (double)party.Members[i].Life / life[i]))
            {
                var heal = Command.Attack(SkillId.Bandage, i);
                if (party.Members[i].Life * 4 <= life[i] * 3 && Can(heal)) return new(seat, heal);
            }
        }
        int target = member.Provoker ?? Enumerable.Range(0, party.Enemies.Count)
            .Where(i => party.Enemies[i].Alive).MinBy(i => party.Enemies[i].Health);
        foreach (var id in hero.Skills.Where(id => !Skill.IsPartyOnly(id)).Append(SkillId.Basic))
        {
            if (member.CanInterrupt(target) && party.Enemies[target].Energy >= 2 && Can(Command.Interrupt(id, target)))
                return new(seat, Command.Interrupt(id, target));
            if (member.CanEmpower(hero) && Can(Command.Empower(id, target))) return new(seat, Command.Empower(id, target));
            if (Can(Command.Attack(id, target))) return new(seat, Command.Attack(id, target));
        }
        throw new InvalidOperationException("Не удалось выбрать удар.");
    }

    private static Result Measure(Character[] heroes, Dungeon room, int seed, Arm arm)
    {
        var party = PartyBattle.Begin(heroes, room, seed, scaleLife: arm != Arm.Original);
        var hits = new int[heroes.Length];
        var life = heroes.Select(h => h.Stats().Life).ToArray();
        int bandages = 0, healed = 0, waves = 0, stopped = 0, interrupts = 0, missed = 0, collapses = 0;
        int opening = party.Members.Count(m => m.Life == 0);
        while (true)
        {
            foreach (var entry in party.Events)
            {
                switch (entry.Event.Kind)
                {
                    case EventKind.EnemyStrike: hits[entry.Seat]++; break;
                    case EventKind.Leech when entry.Event.Skill == SkillId.Bandage:
                        bandages++;
                        healed += entry.Event.Amount;
                        break;
                    case EventKind.Interrupted: interrupts++; break;
                    case EventKind.MissedInterrupt: missed++; break;
                    case EventKind.Wave: waves++; break;
                    case EventKind.WaveStopped: stopped++; break;
                    case EventKind.Collapse: collapses++; break;
                }
            }
            if (party.Over) break;
            Assert.True(party.Play(Choose(party, life)));
        }
        return new(party.Won, party.Round, party.Members.Count(m => m.Life == 0), opening,
            party.Members.Count(m => m.Life == 0 && m.HeroActions == 0), hits,
            bandages, healed, waves, stopped, interrupts, missed, collapses);
    }

    private static Campaign[] Sources() =>
    [
        Veteran(CharacterClassEnum.Warrior, Ascendancy.Berserker, 79001),
        Veteran(CharacterClassEnum.Mage, Ascendancy.Elementalist, 79001),
        Veteran(CharacterClassEnum.Shadow, Ascendancy.Trickster, 79000),
        Veteran(CharacterClassEnum.Ranger, Ascendancy.Marksman, 79002)
    ];

    [Fact]
    public void CompareScalingChallengeAndBandagesAgainstTheSameRooms()
    {
        var sources = Sources();
        var samples = Depths.SelectMany(d => Enumerable.Range(First, Count).Select(seed => (Room: Room(d, seed), Seed: seed))).ToArray();
        var parties = (from arm in Enum.GetValues<Arm>()
                       from depth in Depths
                       select (arm, depth)).ToDictionary(key => key, key =>
                           sources.Select(s => Prepare(s, key.depth, key.arm)).ToArray());
        for (int seats = 2; seats <= sources.Length; seats++)
        {
            var results = Enum.GetValues<Arm>().ToDictionary(arm => arm, arm => samples
                .Select(s => Measure(parties[(arm, s.Room.Depth)][..seats], s.Room, s.Seed, arm)).ToArray());
            foreach (var (arm, rows) in results)
            {
                Assert.Equal(Depths.Length * Count, rows.Length);
                var hits = Enumerable.Range(0, seats).Select(i => rows.Sum(r => r.Hits[i]));
                int gained = rows.Zip(results[Arm.Scaled]).Count(p => p.First.Won && !p.Second.Won);
                int lost = rows.Zip(results[Arm.Scaled]).Count(p => !p.First.Won && p.Second.Won);
                output.WriteLine($"{seats} {arm} won {rows.Count(r => r.Won)} (+{gained}/-{lost}) ticks {rows.Sum(r => r.Ticks)} " +
                    $"fallen {rows.Sum(r => r.Fallen)} early {rows.Sum(r => r.BeforeAny)}/{rows.Sum(r => r.BeforeOwn)} " +
                    $"hits {string.Join("/", hits)} aid {rows.Sum(r => r.Bandages)}/{rows.Sum(r => r.Healed)} " +
                    $"wave {rows.Sum(r => r.Waves)}/{rows.Sum(r => r.Stopped)} interrupts {rows.Sum(r => r.Interrupts)}/{rows.Sum(r => r.Missed)} " +
                    $"collapse {rows.Sum(r => r.Collapses)}");
                Assert.Equal(arm is Arm.Bandage or Arm.Both, rows.Any(r => r.Healed > 0));
                Assert.All(rows, r => Assert.True(r.BeforeAny <= r.BeforeOwn && r.BeforeOwn <= r.Fallen));
            }
            Assert.True(results[Arm.Scaled].Sum(r => r.Ticks) > results[Arm.Original].Sum(r => r.Ticks));
            Assert.True(results[Arm.Challenge].Sum(r => r.Hits[0]) > results[Arm.Scaled].Sum(r => r.Hits[0]));
        }
    }

    [Fact]
    public void CompareOpeningLossesAtOneTenthHealth()
    {
        var sources = Sources();
        // Artificial carry-over damage isolates risk before the first legal action.
        foreach (var arm in new[] { Arm.Scaled, Arm.Challenge })
        {
            var tables = new[] { 9, 26 }.ToDictionary(depth => depth, depth => sources.Select(source =>
            {
                var hero = Prepare(source, depth, arm);
                int max = hero.Stats().Life;
                hero.ChangeHealth(max / 10 - hero.Health, max);
                Assert.Equal(max / 10, hero.Health);
                return hero;
            }).ToArray());
            int lossesBeforeInput = 0;
            for (int seats = 2; seats <= 4; seats++)
            {
                var rows = new List<Result>();
                foreach (var (depth, roster) in tables)
                    foreach (int seed in Enumerable.Range(First, Count))
                        rows.Add(Measure(roster[..seats], Room(depth, seed), seed, arm));
                lossesBeforeInput += rows.Sum(r => r.BeforeAny);
                output.WriteLine($"Risk {seats} {arm} won {rows.Count(r => r.Won)} of {rows.Count} " +
                    $"fallen {rows.Sum(r => r.Fallen)} early {rows.Sum(r => r.BeforeAny)}/{rows.Sum(r => r.BeforeOwn)} " +
                    $"wipe {rows.Count(r => r.BeforeAny == seats)} hits {string.Join("/", Enumerable.Range(0, seats).Select(i => rows.Sum(r => r.Hits[i])))}");
                Assert.All(rows, r => Assert.True(r.BeforeAny <= r.BeforeOwn && r.BeforeOwn <= r.Fallen));
            }
            Assert.True(lossesBeforeInput > 0);
        }
    }
}

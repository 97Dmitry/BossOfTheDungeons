using System.Text.Json;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyBoardTests(ITestOutputHelper output)
{
    private static readonly PartyBoard Board = new();
    private static PartyCampaign Camp(int size = 2) => PartyCampaign.Start(
        Enumerable.Range(1, size).Select(i => new PartyMember($"Союзник {i}", CharacterClassEnum.Shadow)).ToArray(), 9105736);

    private static BoardChoice Find(PartyCampaign run, int seat, string id) =>
        Assert.Single(Board.Choices(run, seat), c => c.Id == id);

    private static void Play(PartyCampaign run, int seat, string id) =>
        Assert.True(run.Play(seat, Find(run, seat, id).Decision));

    private static void ValidateMenu(PartyCampaign run, int seat, string? section = null)
    {
        var list = Board.Choices(run, seat, section: section);
        Assert.All(list, choice => Assert.Equal(seat, choice.Decision.Seat));
        var choices = list.Select(c => new MenuChoice(c.Id, c.Label)).ToList();
        if (section == null) choices.AddRange(Board.Sections(run, seat));
        Assert.Distinct(choices.Select(c => c.Id));
        Assert.All(choices, choice =>
        {
            Assert.InRange(choice.Id.Length, 1, 64);
            Assert.All(choice.Id, c => Assert.True(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or ':' or '.'));
            Assert.DoesNotContain(choice.Label, char.IsControl);
        });
        var snapshot = JsonSerializer.SerializeToUtf8Bytes(new { Lines = Board.Describe(run, seat, section: section), Choices = choices });
        Assert.InRange(snapshot.Length, 1, 128 * 1024);
    }

    [Theory]
    [InlineData("train:ShieldBash", "learn:IronWall", "Удар щитом")]
    [InlineData("learn:IronWall", "train:ShieldBash", "Железная стена")]
    public void TheGuardianSeesWhichLearnedTalentAlreadyFracturesArmourWhenGuarding(
        string learned, string offered, string source)
    {
        var run = PartyCampaign.Start([new("Борис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 29);
        PartyCampaignTests.Through(run, Dungeon.BossInterval);
        Play(run, 1, "reset:talents");
        Play(run, 1, "path:Guardian");
        Play(run, 1, "learn:IronFrame");
        Play(run, 1, "learn:Rivets");
        Play(run, 1, "learn:ShieldLine");
        Play(run, 1, learned);
        int history = run.History.Count;
        var choice = Find(run, 1, offered);
        var preview = Board.Preview(run, 1, choice);
        Assert.Contains(preview!, line => line.Contains(source));
        Assert.Null(Board.Preview(run, 0, choice));
        Assert.Equal(history, run.History.Count);
    }

    [Fact]
    public void TheGuardianCanCompareBothEndsOfInterceptionBeforeSpendingTheLastPoint()
    {
        var run = PartyCampaign.Start([new("Борис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 29);
        PartyCampaignTests.Through(run, Dungeon.BossInterval);
        var path = Find(run, 1, "path:Guardian");
        var overview = Board.Preview(run, 1, path)!;
        Assert.Contains(overview, line => line.Contains(Uniques.For(Ascendancy.Guardian).Name));
        foreach (var branch in PathTalents.Branches(Ascendancy.Guardian))
        {
            Assert.Contains(branch.Advice, overview);
            foreach (var id in branch.Nodes)
                Assert.Contains(overview, line => line.Contains(PathTalents.Describe(id).Name));
        }
        Play(run, 1, path.Id);
        var hero = run.Heroes[1];
        hero.GuardiansDefeated = 4;
        hero.Gold = 85;
        Play(run, 1, "train:Shelter");
        Play(run, 1, "train:Mirror");
        Play(run, 1, "train:Intercept");
        var standFirm = Find(run, 1, "train:StandFirm");
        Assert.Contains(Board.Preview(run, 1, standFirm)!, line => line.Contains("Передышка"));
        Assert.Contains(Board.Preview(run, 1, Find(run, 1, "train:Relief"))!, line => line.Contains("Устоять"));
        Assert.Equal(1, hero.PathPoints);
        Play(run, 1, standFirm.Id);
        Assert.DoesNotContain(Board.Choices(run, 1), c => c.Id == "train:Relief");
        var talents = Board.Describe(run, 1, section: "hero");
        Assert.Contains(talents, line => line.Contains("Изучено · Устоять"));
        Assert.Contains(talents, line => line.Contains("Закрыто до сброса · Передышка"));
        Assert.DoesNotContain(Board.Describe(run, 0, section: "hero"), line => line.Contains("Передышка"));
        var refund = Find(run, 1, "reset:path");
        var details = Board.Preview(run, 1, refund)!;
        Assert.Contains(details, line => line.Contains("Устоять"));
        Assert.Contains(details, line => line.Contains("45 золота"));
        Assert.Null(Board.Preview(run, 0, refund));
        Assert.Equal(85, hero.Gold);
    }

    [Fact]
    public void NeitherAnotherSeatsBagNorTheRandomStreamLeaveTheHost()
    {
        var run = Camp();
        var firstLines = Board.Describe(run, 0);
        var firstChoices = Board.Choices(run, 0);
        var hero = run.Heroes[1];
        hero.Gold = 827316;
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Helmet, null, 5, ItemRate.Magical,
            [new Modifier(ItemPropertyType.Armor, 351827)]));
        Assert.Equal(firstLines, Board.Describe(run, 0));
        Assert.Equal(firstChoices, Board.Choices(run, 0));
        Assert.DoesNotContain(firstLines, line => line.Contains("9105736") || line.Contains("827316"));
        Assert.DoesNotContain("Decision", JsonSerializer.Serialize(firstChoices));
        Assert.Contains(Board.Describe(run, 1), line => line.Contains("827316"));
        var ownItem = Find(run, 1, "equip:1:Helmet");
        Assert.Contains(Board.Preview(run, 1, ownItem)!, line => line.Contains("351827"));
        Assert.Null(Board.Preview(run, 0, ownItem));
        Assert.Empty(Board.Choices(run, 2));
        Assert.Empty(Board.Describe(run, -1));
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OnlyTheActorCanPreviewAndThePartyCanEnterFightAndShareLoot(int size)
    {
        var run = Camp(size);
        for (int i = 0; i < size; i++)
        {
            ValidateMenu(run, i);
            Play(run, i, "skill:Cover");
            Play(run, i, "set:1:Cover");
        }

        Assert.DoesNotContain(Board.Choices(run, 1), c => c.Id.StartsWith("enter:", StringComparison.Ordinal));
        var entry = Find(run, 0, "enter:treasury");
        var scout = Board.Preview(run, 0, entry)!;
        Assert.Contains(scout, line => line.Contains("Сокровищница"));
        Play(run, 0, entry.Id);
        int proposal = run.Pending!.Number;
        for (int i = 0; i < size; i++)
        {
            Assert.Empty(Board.Choices(run, i));
            Assert.Contains(Board.Describe(run, i), line => line.Contains("Сокровищница"));
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, proposal)));
        }

        var battle = run.Battle!;
        int actor = battle.ActiveSeat!.Value;
        int other = (actor + 1) % size;
        var cover = Find(run, actor, $"hit:cover:{other}");
        var state = (battle.Time, battle.Members[actor].Mana, battle.Members[other].Barrier, run.History.Count);
        Assert.Empty(Board.Choices(run, other));
        Assert.Null(Board.Preview(run, other, cover));
        Assert.Null(Board.Preview(run, actor, cover with { Id = "guard" }));
        Assert.Contains(Board.Preview(run, actor, cover)!, line => line.Contains("Барьер +"));
        Assert.Equal(state, (battle.Time, battle.Members[actor].Mana, battle.Members[other].Barrier, run.History.Count));
        Assert.True(run.Play(actor, cover.Decision));
        Assert.Contains(battle.Events, e => e.Event.Skill == SkillId.Cover && e.Seat == other);

        while (run.Battle is { ActiveSeat: int seat })
        {
            ValidateMenu(run, seat);
            var choice = Find(run, seat, "hit:basic:0");
            Assert.Contains(Board.Preview(run, seat, choice)!, line => line.Contains("Враг 1"));
            Assert.True(run.Play(seat, choice.Decision));
        }
        Assert.Equal(1, run.Cleared);
        Assert.Contains(Board.Describe(run, other), line => line.Contains("Победа отряда"));
        var gift = Board.Choices(run, actor).First(c => c.Decision is PartyDecision.OfferGift f && f.To == other);
        var offer = (PartyDecision.OfferGift)gift.Decision;
        var item = run.Gift(actor, offer.ItemId)!;
        Assert.True(run.Play(actor, gift.Decision));
        Assert.Contains(Board.Describe(run, other), line => line.Contains(item.Name));
        Assert.True(run.Play(other, new PartyDecision.Confirm(other, run.Pending!.Number)));
        Assert.Same(item, run.Heroes[other].Inventory.Bag[^1]);
    }

    [Theory]
    [InlineData(Ascendancy.Guardian, "Герой 2 сможет использовать особое свойство")]
    [InlineData(Ascendancy.Berserker, "Герой 2 получит только характеристики")]
    [InlineData(Ascendancy.None, "Герой 2 получит только характеристики")]
    public void BothPlayersSeeWhetherTheRecipientCanUseTheGiftPower(Ascendancy path, string expected)
    {
        var run = PartyCampaign.Start([new("Борис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 29);
        PartyCampaignTests.Through(run, Dungeon.BossInterval);
        if (path != Ascendancy.None)
            Assert.True(run.Play(1, new PartyDecision.Personal(1, new Decision.Specialize(path))));
        var offer = Assert.Single(Board.Choices(run, 0), choice => choice.Decision is PartyDecision.OfferGift gift &&
            run.Gift(0, gift.ItemId)?.Unique == UniqueId.IronEcho);

        void CheckTerms(IEnumerable<string> lines)
        {
            var terms = Assert.Single(lines, line => line.Contains(expected));
            if (path != Ascendancy.Guardian) Assert.Contains("Страж", terms);
        }

        CheckTerms(Board.Preview(run, 0, offer)!);
        Assert.True(run.Play(0, offer.Decision));
        foreach (int seat in new[] { 0, 1 })
        {
            CheckTerms(Board.Describe(run, seat));
            CheckTerms(PartyCampView.Build(run, seat).Details(0).Select(line => line.Text));
        }
        Assert.DoesNotContain(Board.Describe(run, 0), line => line.Contains("Примерка"));
        Assert.Contains(Board.Describe(run, 1), line => line.Contains("Примерка"));
    }

    [Fact]
    public void TheFullTacticalPathToTheAtlasIsRepresentableAsSeatChoices()
    {
        var source = PartyCampaignTests.AtlasStart();
        var run = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
        foreach (var action in source.History)
        {
            if (action is PartyDecision.Propose) ValidateMenu(run, action.Seat);
            if (action is not PartyDecision.Confirm)
                Assert.Contains(Board.Choices(run, action.Seat), choice => choice.Decision == action);
            Assert.True(run.Play(action.Seat, action));
        }
        Assert.Equal(source.Cleared, run.Cleared);
        Assert.Equal(source.ElapsedTicks, run.ElapsedTicks);

        Play(run, 1, "prayer:Return");
        Play(run, 0, "patrol:Gardens:Return:1");
        foreach (var seat in run.Pending!.Waiting)
        {
            var lines = Board.Describe(run, seat);
            Assert.Contains(lines, line => line.Contains("Солёные сады"));
            Assert.Contains(lines, line => line.Contains("О возврате"));
            Assert.Contains(lines, line => line.Contains("Герой 2") && line.Contains("запас"));
            Assert.True(run.Play(seat, new PartyDecision.Confirm(seat, run.Pending.Number)));
        }
        Assert.Equal(1, run.Battle!.PrayerPayer);
        PartyCampaignTests.Win(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.Contains(Board.Choices(run, run.Leader), c => c.Id == "extract");
        Assert.DoesNotContain(Board.Choices(run, 1), c => c.Decision is PartyDecision.Personal { Action: Decision.BuyPrayer });
    }

    [Fact]
    public void EndgameMenuRemainsBoundedWithLargeBagsAllSkillsAndFourPrayerOwners()
    {
        var run = PartyRelease.Start(1, 4, 79401);
        var result = new PartyRelease(run, PartyRelease.Arm.NoRescue).Measure();
        Assert.True(result.Won);
        foreach (var hero in run.Heroes)
        {
            hero.RestoreLife(1);
            foreach (var prayer in Prayers.All) hero.AddPrayer(prayer, 1);
            foreach (var id in Skill.OrdinaryFor(hero).Concat(Grimoire.All))
                if (!hero.Knows(id)) hero.Study(id);
            foreach (var support in hero.Links.Keys.ToArray()) hero.Unlink(support);
            for (int i = 0; i < 10_000; i++) hero.Inventory.Backpack.Add(run.Shops[0].Products[0]);
        }
        var seat = run.Leader;
        var leader = run.Heroes[seat];
        leader.Gold = 10000;
        leader.Shards = 10000;
        if (run.Atlas!.Talents.Count > 0) Assert.True(run.Atlas.Refund(leader));
        PartyCampaignTests.Agree(run, new Decision.LearnAtlas(AtlasTalent.Cartography));
        PartyCampaignTests.Agree(run, new Decision.LearnAtlas(AtlasTalent.DoubleHazard));
        var list = Board.Choices(run, seat);
        Assert.Contains(list, c => c.Id == "trial:Foundry:Return:3");
        Assert.Contains(list, c => c.Id == "sell:" + (run.Heroes[seat].Inventory.Bag.Count - 1));
        Assert.DoesNotContain(list, c => c.Id == "sell:0");
        int first = Board.LastBagPage(run.Heroes[seat]);
        var old = Assert.Single(Board.Choices(run, seat, first), c => c.Id == "sell:0");
        Assert.Null(Board.Preview(run, seat, old));
        Assert.NotEmpty(Board.Preview(run, seat, old, first)!);
        var packet = JsonSerializer.SerializeToUtf8Bytes(new { Lines = Board.Describe(run, seat), Choices = list });
        output.WriteLine($"Открыто {list.Count} действий, {packet.Length} байт.");
        ValidateMenu(run, seat);
        foreach (var section in Board.Sections(run, seat))
            ValidateMenu(run, seat, section.Id["section-".Length..]);
        var dangerous = new Decision.Venture(District.Foundry, true, new AtlasRoute(true, true, true));
        var proposal = new PartyDecision.Propose(seat, dangerous.WithPrayer(Prayer.Return), 3);
        Assert.Contains(Board.Choices(run, seat, section: "map.111"), c => c.Decision == proposal);
        Assert.True(run.Play(seat, proposal));
        Assert.Contains(Board.Describe(run, 3), line => line.Contains("Осада") && line.Contains("Поднятая тревога"));
    }

    [Theory]
    [InlineData(Rescue.Spark)]
    [InlineData(Rescue.Seal)]
    public void FallenHeroCanSeeThePayerAndConsequenceDuringTheOffer(Rescue item)
    {
        var run = RevivalTests.Opportunity(item);
        Assert.Empty(Board.Choices(run, 2));
        Play(run, 0, "revive:2");
        var lines = Board.Describe(run, 2);
        Assert.Contains(lines, line => line.Contains(Rescues.Name(item)));
        Assert.Contains(lines, line => line.Contains("Ива") && line.Contains("Огонь"));
        Assert.Contains(lines, line => line.Contains("После воскрешения · жизнь"));
        Assert.Contains(lines, line => line.Contains(item == Rescue.Seal ? "Штраф до конца" : "один ход"));
        Assert.Empty(Board.Choices(run, 0));
    }
}

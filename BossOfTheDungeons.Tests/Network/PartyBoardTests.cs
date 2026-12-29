using System.Text.Json;
using BossOfTheDungeons.Network;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyBoardTests(ITestOutputHelper output)
{
    private static PartyCampaign Camp(int size = 2) => PartyCampaign.Start(
        Enumerable.Range(1, size).Select(i => new PartyMember($"Союзник {i}", CharacterClassEnum.Shadow)).ToArray(), 9105736);

    private static BoardChoice Find(PartyCampaign run, int seat, string id) =>
        Assert.Single(PartyBoard.Choices(run, seat), c => c.Id == id);

    private static void Play(PartyCampaign run, int seat, string id) =>
        Assert.True(run.Play(seat, Find(run, seat, id).Decision));

    private static void ValidateMenu(PartyCampaign run, int seat, string? section = null)
    {
        var list = PartyBoard.Choices(run, seat, section: section);
        Assert.All(list, choice => Assert.Equal(seat, choice.Decision.Seat));
        var choices = list.Select(c => new MenuChoice(c.Id, c.Label)).ToList();
        if (section == null) choices.AddRange(PartyBoard.Sections(run, seat));
        Assert.Distinct(choices.Select(c => c.Id));
        Assert.All(choices, choice =>
        {
            Assert.InRange(choice.Id.Length, 1, 64);
            Assert.All(choice.Id, c => Assert.True(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or ':' or '.'));
            Assert.DoesNotContain(choice.Label, char.IsControl);
        });
        var snapshot = JsonSerializer.SerializeToUtf8Bytes(new { Lines = PartyBoard.Describe(run, seat, section: section), Choices = choices });
        Assert.InRange(snapshot.Length, 1, 128 * 1024);
    }

    [Fact]
    public void NeitherAnotherSeatsBagNorTheRandomStreamLeaveTheHost()
    {
        var run = Camp();
        var firstLines = PartyBoard.Describe(run, 0);
        var firstChoices = PartyBoard.Choices(run, 0);
        var hero = run.Heroes[1];
        hero.Gold = 827316;
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Helmet, null, 5, ItemRate.Magical,
            [new Modifier(ItemPropertyType.Armor, 351827)]));
        Assert.Equal(firstLines, PartyBoard.Describe(run, 0));
        Assert.Equal(firstChoices, PartyBoard.Choices(run, 0));
        Assert.DoesNotContain(firstLines, line => line.Contains("9105736") || line.Contains("827316"));
        Assert.DoesNotContain("Decision", JsonSerializer.Serialize(firstChoices));
        Assert.Contains(PartyBoard.Describe(run, 1), line => line.Contains("827316"));
        var ownItem = Find(run, 1, "equip:1:Helmet");
        Assert.Contains(PartyBoard.Preview(run, 1, ownItem)!, line => line.Contains("351827"));
        Assert.Null(PartyBoard.Preview(run, 0, ownItem));
        Assert.Empty(PartyBoard.Choices(run, 2));
        Assert.Empty(PartyBoard.Describe(run, -1));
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

        Assert.DoesNotContain(PartyBoard.Choices(run, 1), c => c.Id.StartsWith("enter:", StringComparison.Ordinal));
        var entry = Find(run, 0, "enter:treasury");
        var scout = PartyBoard.Preview(run, 0, entry)!;
        Assert.Contains(scout, line => line.Contains("Сокровищница"));
        Play(run, 0, entry.Id);
        int proposal = run.Pending!.Number;
        for (int i = 0; i < size; i++)
        {
            Assert.Empty(PartyBoard.Choices(run, i));
            Assert.Contains(PartyBoard.Describe(run, i), line => line.Contains("Сокровищница"));
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, proposal)));
        }

        var battle = run.Battle!;
        int actor = battle.ActiveSeat!.Value;
        int other = (actor + 1) % size;
        var cover = Find(run, actor, $"hit:cover:{other}");
        var state = (battle.Time, battle.Members[actor].Mana, battle.Members[other].Barrier, run.History.Count);
        Assert.Empty(PartyBoard.Choices(run, other));
        Assert.Null(PartyBoard.Preview(run, other, cover));
        Assert.Null(PartyBoard.Preview(run, actor, cover with { Id = "guard" }));
        Assert.Contains(PartyBoard.Preview(run, actor, cover)!, line => line.Contains("Барьер +"));
        Assert.Equal(state, (battle.Time, battle.Members[actor].Mana, battle.Members[other].Barrier, run.History.Count));
        Assert.True(run.Play(actor, cover.Decision));
        Assert.Contains(battle.Events, e => e.Event.Skill == SkillId.Cover && e.Seat == other);

        while (run.Battle is { ActiveSeat: int seat })
        {
            ValidateMenu(run, seat);
            var choice = Find(run, seat, "hit:basic:0");
            Assert.Contains(PartyBoard.Preview(run, seat, choice)!, line => line.Contains("Враг 1"));
            Assert.True(run.Play(seat, choice.Decision));
        }
        Assert.Equal(1, run.Cleared);
        Assert.Contains(PartyBoard.Describe(run, other), line => line.Contains("Победа отряда"));
        var gift = PartyBoard.Choices(run, actor).First(c => c.Decision is PartyDecision.OfferGift f && f.To == other);
        var offer = (PartyDecision.OfferGift)gift.Decision;
        var item = run.Gift(actor, offer.ItemId)!;
        Assert.True(run.Play(actor, gift.Decision));
        Assert.Contains(PartyBoard.Describe(run, other), line => line.Contains(item.Name));
        Assert.True(run.Play(other, new PartyDecision.Confirm(other, run.Pending!.Number)));
        Assert.Same(item, run.Heroes[other].Inventory.Bag[^1]);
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
                Assert.Contains(PartyBoard.Choices(run, action.Seat), choice => choice.Decision == action);
            Assert.True(run.Play(action.Seat, action));
        }
        Assert.Equal(source.Cleared, run.Cleared);
        Assert.Equal(source.ElapsedTicks, run.ElapsedTicks);

        Play(run, 1, "prayer:Return");
        Play(run, 0, "patrol:Gardens:Return:1");
        foreach (var seat in run.Pending!.Waiting)
        {
            var lines = PartyBoard.Describe(run, seat);
            Assert.Contains(lines, line => line.Contains("Солёные сады"));
            Assert.Contains(lines, line => line.Contains("О возврате"));
            Assert.Contains(lines, line => line.Contains("Герой 2") && line.Contains("запас"));
            Assert.True(run.Play(seat, new PartyDecision.Confirm(seat, run.Pending.Number)));
        }
        Assert.Equal(1, run.Battle!.PrayerPayer);
        PartyCampaignTests.Win(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.Contains(PartyBoard.Choices(run, run.Leader), c => c.Id == "extract");
        Assert.DoesNotContain(PartyBoard.Choices(run, 1), c => c.Decision is PartyDecision.Personal { Action: Decision.BuyPrayer });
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
        var list = PartyBoard.Choices(run, seat);
        Assert.Contains(list, c => c.Id == "trial:Foundry:Return:3");
        Assert.Contains(list, c => c.Id == "sell:" + (run.Heroes[seat].Inventory.Bag.Count - 1));
        Assert.DoesNotContain(list, c => c.Id == "sell:0");
        int first = PartyBoard.LastBagPage(run.Heroes[seat]);
        var old = Assert.Single(PartyBoard.Choices(run, seat, first), c => c.Id == "sell:0");
        Assert.Null(PartyBoard.Preview(run, seat, old));
        Assert.NotEmpty(PartyBoard.Preview(run, seat, old, first)!);
        var packet = JsonSerializer.SerializeToUtf8Bytes(new { Lines = PartyBoard.Describe(run, seat), Choices = list });
        output.WriteLine($"Открыто {list.Count} действий, {packet.Length} байт.");
        ValidateMenu(run, seat);
        foreach (var section in PartyBoard.Sections(run, seat))
            ValidateMenu(run, seat, section.Id["section-".Length..]);
        var dangerous = new Decision.Venture(District.Foundry, true, new AtlasRoute(true, true, true));
        var proposal = new PartyDecision.Propose(seat, dangerous.WithPrayer(Prayer.Return), 3);
        Assert.Contains(PartyBoard.Choices(run, seat, section: "map.111"), c => c.Decision == proposal);
        Assert.True(run.Play(seat, proposal));
        Assert.Contains(PartyBoard.Describe(run, 3), line => line.Contains("Осада") && line.Contains("Поднятая тревога"));
    }

    [Theory]
    [InlineData(Rescue.Spark)]
    [InlineData(Rescue.Seal)]
    public void FallenHeroCanSeeThePayerAndConsequenceDuringTheOffer(Rescue item)
    {
        var run = RevivalTests.Opportunity(item);
        Assert.Empty(PartyBoard.Choices(run, 2));
        Play(run, 0, "revive:2");
        var lines = PartyBoard.Describe(run, 2);
        Assert.Contains(lines, line => line.Contains(Rescues.Name(item)));
        Assert.Contains(lines, line => line.Contains("Ива") && line.Contains("Огонь"));
        Assert.Contains(lines, line => line.Contains("Вернётся с жизнью"));
        Assert.Contains(lines, line => line.Contains(item == Rescue.Seal ? "Штраф до конца" : "один ход"));
        Assert.Empty(PartyBoard.Choices(run, 0));
    }
}

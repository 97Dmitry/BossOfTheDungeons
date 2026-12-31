using System.Text.Json;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyBoardSectionsTests
{
    private static readonly PartyBoard Board = new();
    private static void Confirm(PartyCampaign run)
    {
        var proposal = run.Pending!;
        foreach (int i in proposal.Waiting)
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, proposal.Number)));
        Assert.Null(run.Pending);
    }

    private static string[] Apply(PartyCampaign run, PartyDecision action, string? section = null, int page = 0)
    {
        int seat = action.Seat;
        int revision = run.History.Count;
        var choices = Board.Choices(run, seat, page, section);
        var choice = Assert.Single(choices, c => c.Decision == action);
        var preview = Board.Preview(run, seat, choice, page, section)!;
        Assert.NotEmpty(preview);
        Assert.InRange(JsonSerializer.SerializeToUtf8Bytes(preview).Length, 1, 128 * 1024);
        Assert.Equal(revision, run.History.Count);
        Assert.True(run.Play(seat, choice.Decision));
        return preview;
    }

    [Fact]
    public void TheLeaderCanReturnFromAnnasRecordToLukasQuestionWithoutVoting()
    {
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 5);
        PartyCampaignTests.Through(run, Dungeon.BossInterval);
        int decisions = run.History.Count;
        const string anna = "story.Gates.Return";
        Assert.Contains(Board.Sections(run, 0, section: RoomStory.Section), c => c.Id == $"section-{anna}");
        Assert.Empty(Board.Choices(run, 0, section: anna));
        Assert.Equal(StoryChapter.Gates, RoomStory.Capture(run, anna)!.Chapter);
        Assert.Contains(Board.Sections(run, 0, section: anna), c => c.Id == "section-names");
        Assert.Equal(StoryChapter.Bridges, RoomStory.Capture(run, RoomStory.Section)!.Chapter);
        Assert.Equal(3, Board.Choices(run, 0, section: RoomStory.Section).Count);
        Assert.Null(run.Pending);
        Assert.Equal(decisions, run.History.Count);
    }

    [Fact]
    public void ContractSlotAndCostAreVotedOnAndRewardsArePersonal()
    {
        var source = PartyCampaignTests.AtlasStart();
        var run = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
        foreach (var action in source.History)
        {
            if (run.OffersContracts) break;
            Assert.True(run.Play(action.Seat, action));
        }
        Assert.True(run.OffersContracts);
        Assert.Contains(Board.Sections(run, 0), s => s.Id == "section-contracts");
        Assert.Empty(Board.Choices(run, 1, section: "contracts"));
        foreach (var hero in run.Heroes) hero.Shards = EchoContract.Price;
        run.Heroes[1].Shards--;
        Assert.Empty(Board.Choices(run, 0, section: "contracts"));
        run.Heroes[1].Shards++;
        var choices = Board.Choices(run, 0, section: "contracts");
        var expected = Enum.GetValues<ContractKind>().SelectMany(EchoContract.Options);
        Assert.Equal(expected, choices.Select(c => Assert.IsType<PartyDecision.Propose>(c.Decision).Action));
        var order = new Decision.Sign(ContractKind.Pilgrimage, Slot.Weapon2, WeaponItemTypeEnum.Shield);
        var preview = Apply(run, new PartyDecision.Propose(0, order), "contracts");
        Assert.Contains(preview, l => l.Contains("оск."));
        for (int i = 0; i < run.Heroes.Count; i++)
        {
            var reward = run.Offer(i, order)!.Reward;
            var lines = Board.Describe(run, i);
            Assert.Contains(lines, line => line.Contains(reward.Name));
            Assert.Contains(lines, line => line.Contains(reward.Affixes[1].ToString()));
            Assert.Empty(Board.Sections(run, i));
        }
        Confirm(run);
        Assert.All(run.Contracts, contract => Assert.Equal(order, contract!.Order));
        Assert.All(run.Heroes, h => Assert.Equal(0, h.Shards));
        Assert.DoesNotContain(Board.Sections(run, 0), s => s.Id == "section-contracts");
        PartyCampaignTests.Agree(run, new Decision.Enter(Route.Treasury));
        PartyCampaignTests.Win(run);
        var repeat = Assert.Single(Board.Choices(run, 0), c => c.Id == "enter:treasury");
        Assert.Contains(Board.Preview(run, 0, repeat)!, l => l.Contains("сорвёт контракт"));
    }

    [Fact]
    public void LeaderCanCombineEachAllowedMapWithStakesAndAnotherPlayersPrayer()
    {
        var run = PartyCampaignTests.AtlasStart();
        run.Heroes[1].AddPrayer(Prayer.Return, 1);
        Assert.Empty(Board.Choices(run, 1, section: "map.100"));
        Assert.Empty(Board.Choices(run, 0, section: "map.111"));
        var sections = Board.Sections(run, 0).Where(s => s.Id.StartsWith("section-map.", StringComparison.Ordinal));
        var maps = sections.Select(s => s.Id[8..]).ToArray();
        Assert.Equal(5, maps.Length);
        foreach (string key in maps)
        {
            var choices = Board.Choices(run, 0, section: key);
            var unblessed = choices.Where(c => c.Decision is PartyDecision.Propose { Payer: null });
            Assert.Equal(6, unblessed.Count());
            foreach (var option in unblessed)
            {
                var order = Assert.IsType<Decision.Venture>(Assert.IsType<PartyDecision.Propose>(option.Decision).Action);
                Assert.NotEqual(District.Heart, order.District);
                Assert.NotNull(order.Route);
                var withPrayer = new PartyDecision.Propose(0, order.WithPrayer(Prayer.Return), 1);
                var preview = Apply(run, withPrayer, key);
                Assert.Contains(preview, l => l.Contains(order.Peril ? "Пролом" : "Дозор"));
                Assert.Contains(preview, l => l.Contains("О возврате"));
                Assert.True(run.Play(1, new PartyDecision.Decline(1, run.Pending!.Number)));
            }
        }
        var route = new Decision.Venture(District.Gardens, false, new AtlasRoute(Direct: true));
        Apply(run, new PartyDecision.Propose(0, route.WithPrayer(Prayer.Return), 1), "map.100");
        var prizes = run.Heroes.Select((_, seat) => run.Scout(seat, route)!.Visit!.Prize).ToArray();
        for (int i = 0; i < run.Heroes.Count; i++)
        {
            var lines = Board.Describe(run, i);
            Assert.Contains(lines, l => l.Contains(prizes[i].Drops[0].Affixes[0].ToString()));
            var own = prizes[i].Drops.SelectMany(d => d.Affixes).Select(a => a.ToString());
            var others = prizes[1 - i].Drops.SelectMany(d => d.Affixes).Select(a => a.ToString()).Except(own);
            foreach (string other in others) Assert.DoesNotContain(lines, l => l.EndsWith("  " + other, StringComparison.Ordinal));
        }
        Confirm(run);
        Assert.True(run.Atlas!.CurrentRoute.Direct);
        PartyCampaignTests.Win(run);
        Assert.Empty(Board.Sections(run, 0));
        Assert.Empty(Board.Choices(run, 0, section: "map.100"));
        Assert.Contains(Board.Choices(run, 0), c => c.Decision == new PartyDecision.Propose(0, new Decision.Venture(District.Gardens, true)));
        Apply(run, new PartyDecision.Propose(0, new Decision.Extract()));
        Confirm(run);
        Assert.Contains(Board.Describe(run, 1), line => line.Contains("Вывезено"));
    }

    [Fact]
    public void AtlasRefundShowsTheRemainingGoldOnlyToThePayer()
    {
        var run = PartyCampaignTests.AtlasStart();
        var owner = run.Heroes[1];
        // Make an accidental balance disclosure distinguishable from ordinary prices in the menu.
        owner.Gold = 827_316;
        var path = owner.Path;
        Apply(run, new PartyDecision.Propose(0, new Decision.LearnAtlas(AtlasTalent.Guides)));
        Confirm(run);
        Apply(run, new PartyDecision.Propose(0, new Decision.RefundAtlas(), 1));
        string remaining = (owner.Gold - Atlas.RefundPrice).ToString();
        Assert.Contains(Board.Describe(run, 0), l => l.Contains("Герой 2 платит"));
        Assert.DoesNotContain(Board.Describe(run, 0), l => l.Contains(remaining));
        Assert.Contains(Board.Describe(run, 1), l => l.Contains(remaining));
        Confirm(run);
        Assert.Empty(run.Atlas!.Talents);
        Assert.Equal(remaining, owner.Gold.ToString());
        Apply(run, new PartyDecision.Personal(1, new Decision.Refund()), "hero");
        Apply(run, new PartyDecision.Personal(1, new Decision.RefundPath()), "hero");
        Assert.Empty(owner.Learned);
        Assert.Empty(owner.Disciplines);
        Assert.Equal(path, owner.Path);
        foreach (var infusion in Enum.GetValues<Infusion>().Skip(1).Append(Infusion.None))
        {
            Apply(run, new PartyDecision.Personal(1, new Decision.Infuse(infusion)), "hero");
            Assert.Equal(infusion, owner.Infusion);
        }
        owner.Gold = 0;
        Assert.Empty(Board.Choices(run, 1, section: "shop"));
        Assert.Contains(Board.Describe(run, 1, section: "shop"), l => l.Contains("Примерка"));
    }

    [Fact]
    public void ForgePreviewDoesNotRollAndTemperingClosesTheItemMenu()
    {
        var run = PartyCampaignTests.AtlasStart();
        var hero = run.Heroes[0];
        var bag = hero.Inventory.Backpack;
        int index = bag.Count;
        bag.Add(ForgeItems.Ring);
        bag.Add(ForgeItems.Blade);
        hero.Shards = 50;
        string ring = $"forge.{index}", blade = $"forge.{index + 1}";
        Assert.Contains(Board.Sections(run, 0), s => s.Id == $"section-{ring}");
        Assert.Empty(Board.Choices(run, 0, section: "forge.-1"));
        Assert.Empty(Board.Choices(run, 0, section: "forge.999999999"));
        var order = new PartyDecision.Personal(0, new Decision.Temper(index, 1));
        hero.AddEssence(DamageType.FireDamage, -hero.EssenceCount(DamageType.FireDamage));
        var without = Board.Choices(run, 0, section: ring);
        Assert.DoesNotContain(without, c => c.Decision == order);
        Assert.DoesNotContain(without, c => c.Decision == new PartyDecision.Personal(0, new Decision.Forge(index, 0)));
        Assert.Contains(Board.Describe(run, 0, section: ring), line => line.Contains("40%"));
        hero.AddEssence(DamageType.FireDamage, 2);
        hero.AddEssence(DamageType.HolyDamage, 1);
        var engraving = Apply(run, new PartyDecision.Personal(0, new Decision.Inscribe(index, Sigil.Chorus)), ring);
        Assert.Contains(engraving, l => l.Contains("два кольца"));
        Assert.Equal(Sigil.Chorus, bag[index].Sigil);
        var refine = Apply(run, new PartyDecision.Personal(0, new Decision.Refine(index + 1, 0, DamageType.HolyDamage)), blade);
        Assert.Contains(refine, l => l.Contains("75%"));
        Assert.Contains(refine, l => l.Contains("25%"));
        Assert.True(bag[index + 1].Refined);
        Apply(run, new PartyDecision.Personal(0, new Decision.Forge(index + 1, 1)), blade);
        var temper = Apply(run, order, ring);
        Assert.Contains(temper, l => l.Contains("40%"));
        Assert.Contains(temper, l => l.Contains("20%"));
        Assert.True(bag[index].Sealed);
        Assert.Equal(0, hero.EssenceCount(DamageType.FireDamage));
        Assert.Equal(50 - Sigils.Cost - 4 - ItemGenerator.ReforgeCost - 12, hero.Shards);
        Assert.Empty(Board.Choices(run, 0, section: ring));
        Assert.DoesNotContain(Board.Sections(run, 0), s => s.Id == $"section-{ring}");
    }

    [Fact]
    public void TransferKeepsTheOriginalTargetWhenPagingToAnotherDonor()
    {
        var run = PartyCampaignTests.AtlasStart();
        var hero = run.Heroes[1];
        var bag = hero.Inventory.Backpack;
        int donor = bag.Count;
        bag.Add(new Item(ItemTypeEnum.Amulet, null, 15, ItemRate.Magical,
            [new(ItemPropertyType.Life, 33, 1), new(ItemPropertyType.Mana, 1, 4)]));
        for (int i = 0; i < 13; i++) bag.Add(ForgeItems.Ring);
        int index = bag.Count;
        bag.Add(new Item(ItemTypeEnum.Ring, null, 15, ItemRate.Magical,
            [new(ItemPropertyType.Power, 4, 2), new(ItemPropertyType.Dexterity, 4, 2)]));
        string section = $"forge.{index}";
        hero.Shards = TransferPlan.Cost;
        var action = new PartyDecision.Personal(1, new Decision.Transfer(index, donor, 0, null));
        var choice = Assert.Single(Board.Choices(run, 1, 1, section), c => c.Decision == action);
        Assert.Null(Board.Preview(run, 1, choice, 0, section));
        Assert.Null(Board.Preview(run, 0, choice, 1, section));
        var preview = Apply(run, action, section, 1);
        Assert.Contains(preview, l => l.Contains("исчезнет целиком"));
        Assert.Equal(index, bag.Count);
        Assert.True(bag[^1].HasImprint);
        Assert.Equal(0, hero.Shards);
    }
}

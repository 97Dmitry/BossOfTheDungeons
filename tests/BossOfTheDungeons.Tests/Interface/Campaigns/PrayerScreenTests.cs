using BossOfTheDungeons.Tests.Persistence;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PrayerScreenTests
{
    [Theory]
    [InlineData("cleansing.json", 1, "Молитва об очищении", 337, 3)]
    [InlineData("respite.json", 6, "Молитва о передышке", 383, 2)]
    public void ReviewNamesTheTriggeredPrayerAndRestoresHealthAndFlaskCount(
        string file, int triggerIndex, string label, int life, int flasks)
    {
        var run = ExampleSave.Open(file).ReadForReview()!.Solo!;
        Assert.Equal(life, run.Hero.Health);
        Assert.Equal(flasks, run.Hero.Flasks);
        var review = new BattleReview(run, run.Encounters[^1]);
        var panel = new Panel();
        BattleLog.Append(panel, review.Turns[triggerIndex].Result);
        Assert.Single(panel, line => line.Text.Contains(label));
        var script = new ScriptedTerminal(triggerIndex == 1 ? ["", "w", "w", "0", "0"] : ["", "0", "0"]);
        Chronicle.ReadOnly(run, new Menu(script));
        Assert.Equal(0, script.Remaining);
        Assert.Contains("сработала", script.Frames[^2]);
    }

    [Theory]
    [InlineData(42, 16, "e")]
    [InlineData(75, 24, "у")]
    [InlineData(76, 16, "e")]
    [InlineData(120, 36, "у")]
    public void ShopStockIsPersonalAndBothEntrancesAllowCancellation(int width, int height, string key)
    {
        var run = EchoCheckpoint.Before(5);
        var hero = run.Hero;
        hero.Gold = 1200;
        int writes = 0;
        string shop = (run.Shop.Products.Count + 2).ToString();
        var terminal = new ScriptedTerminal("6", shop, "1", "1", "1", "2", "1", "0", "0",
            "w", "w", "w", "w", "w", key, "0", "1", "1", "2", "0", key, "2", "2")
        { Width = width, Height = height };
        new CampScreen(new Session(run, new Menu(terminal), () => writes++)).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(2, writes);
        Assert.Equal(1200 - Prayers.Price(Prayer.Return), hero.Gold);
        Assert.False(run.Shop.Available(Prayer.Return));
        Assert.Equal(0, hero.Count(Prayer.Return));
        Assert.Equal(Prayer.Return, run.Battle!.Prayer);
        Assert.Equal(Prayer.Return, run.History[^1].ChosenPrayer);
        Assert.Contains("Молитвы", terminal.Frames[2]);
        Assert.Contains("О возврате", terminal.Frames[2]);
        Assert.Contains("600", terminal.Frames[2]);
        Assert.Contains("куплено", terminal.Frames[6]);
        Assert.Equal(3, terminal.Frames.Count(f => f.Contains("Молитва перед боем")));
        Assert.Contains(terminal.Frames, f => f.Contains("Без молитвы"));
        Assert.Contains("запас 1 → 0", terminal.Frames[^1]);
        Assert.Matches(@"Молитва расходуется при входе в\s+бой, даже если она не\s+сработает\.", terminal.Frames[^1]);
        var battle = new BattleView(hero, run.Battle, run.Seed, 0).Build();
        Assert.Contains(battle.Details(0), line => line.Text.Contains("О возврате"));
        Assert.Contains(battle.Details(0), line => line.Text.Contains(Prayers.Description(Prayer.Return)));
        Assert.All(terminal.Frames, f => Assert.All(f.Split('\n'), line => Assert.True(line.Length < width)));
    }

    [Theory]
    [InlineData(42, 16, 1)]
    [InlineData(75, 16, 2)]
    [InlineData(76, 16, 5)]
    [InlineData(120, 36, 11)]
    [InlineData(42, 16, 21)]
    public void ProtectionOfferExplainsTheThresholdAndFatalHitBeforePurchase(int width, int height, int stock)
    {
        var run = EchoCheckpoint.Before(5);
        run.Hero.Gold = 320;
        run.Hero.AddPrayer(Prayer.Protection, stock);
        var terminal = new ScriptedTerminal("s", "]", "]", "]", "]", "0") { Width = width, Height = height };
        int writes = 0;
        PrayerScreen.Shop(new Session(run, new Menu(terminal), () => writes++));
        Assert.Contains($"О защите · запас {stock}", terminal.Frames[1]);
        Assert.Contains("Цена 320 золота · у вас 320", terminal.Frames[1]);
        Assert.Contains(terminal.Frames, f => f.Contains("25%"));
        Assert.Contains(terminal.Frames, f => f.Contains("20%"));
        Assert.Matches(@"От\s+смертельного\s+удара\s+молитва\s+не\s+спасёт\.", terminal.Frames[^1]);
        Assert.Equal(stock, run.Hero.Count(Prayer.Protection));
        Assert.Equal(0, writes);
        Assert.Equal(0, terminal.Remaining);
    }

    [Fact]
    public void DecliningPrayerAtTheAtlasForkPreservesLootAndDoesNotAffectExtraction()
    {
        var run = AtlasCheckpoint.Open();
        run.Hero.Gold = 1000;
        Assert.True(run.Play(new Decision.BuyPrayer(Prayer.Cleansing)));
        var menu = new Menu(new ScriptedTerminal("2", "1", "1"));
        int writes = 0;
        new AtlasScreen(new Session(run, menu, () => writes++)).Map();
        Assert.Equal(Prayer.None, run.Battle!.Prayer);
        Assert.Equal(1, run.Hero.Count(Prayer.Cleansing));
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        var cargo = run.Atlas!.Cargo;
        var cancelled = new ScriptedTerminal("2", "2", "0", "0");
        var fork = new AtlasScreen(new Session(run, new Menu(cancelled), () => writes++));
        Assert.False(fork.Continue());
        Assert.Equal(0, cancelled.Remaining);
        Assert.Contains("Молитва перед боем", cancelled.Frames[1]);
        Assert.Equal(1, writes);
        Assert.Same(cargo, run.Atlas.Cargo);
        var exit = new ScriptedTerminal("3", "2", "1");
        Assert.True(new AtlasScreen(new Session(run, new Menu(exit), () => writes++)).Continue());
        Assert.Equal(2, writes);
        Assert.Equal(1, run.Hero.Count(Prayer.Cleansing));
        Assert.DoesNotContain(exit.Frames, f => f.Contains("Молитва перед боем"));
    }

    [Fact]
    public void ADeadlyOpeningAnnouncesTheReturnBeforeShowingTheForkAgain()
    {
        var (run, _) = PrayerReplayTests.BeforeDeadlyOpening();
        var cargo = run.Atlas!.Cargo;
        int writes = 0;
        var terminal = new ScriptedTerminal("2", "2", "2", "1", "3", "2", "1");
        var atlas = new AtlasScreen(new Session(run, new Menu(terminal), () => writes++));
        Assert.True(atlas.Continue());
        Assert.Equal(1, writes);
        Assert.True(run.LastReturned);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.Contains("на развилку с прежней добычей", terminal.Frames[3]);
        Assert.Contains(AtlasScreen.AtRisk(run.Atlas), terminal.Frames[3]);
        Assert.Same(cargo, run.Atlas.Cargo);
        Assert.True(atlas.Continue());
        Assert.Equal(2, writes);
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Добыча доставлена", terminal.Frames[^1]);
        Assert.DoesNotContain("Молитва о возврате", terminal.Frames[^1]);
    }

    [Fact]
    public void FinalTrialReturnAndRepeatedEntryHaveDifferentReviewRows()
    {
        var run = AtlasCheckpoint.AfterThreeCrowns();
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        Assert.True(run.Play(new Decision.BuyPrayer(Prayer.Return)));
        var entry = new ScriptedTerminal("6", "1", "2", "2");
        new AtlasScreen(new Session(run, new Menu(entry), () => { })).Map();
        Assert.Equal(0, entry.Remaining);
        Assert.Contains("Молитва перед боем", entry.Frames[2]);
        Assert.Equal(Prayer.Return, run.Battle!.Prayer);
        int encounter = run.Encounters.Count;
        var play = new ScriptedTerminal(Enumerable.Repeat("1", 60).ToArray());
        new BattleScreen(new Session(run, new Menu(play), () => { })).Open();
        Assert.True(run.LastReturned);
        Assert.Equal(1, run.Returns);
        Assert.Contains("Возврат", play.Frames[^1]);
        Assert.Contains("к выбору карты", play.Frames[^1]);
        Assert.Equal(CampaignState.Camp, run.State);
        Assert.Equal(0, run.Hero.Count(Prayer.Return));
        var retry = new ScriptedTerminal("6", "1", "1", "1", "2");
        int writes = 0;
        new AtlasScreen(new Session(run, new Menu(retry), () => writes++)).Map();
        Assert.Equal(0, retry.Remaining);
        Assert.Equal(2, retry.Frames.Count(f => f.Contains("Войти без молитвы")));
        Assert.Equal(1, writes);
        Assert.Equal(encounter + 1, run.Encounters.Count);
        Assert.Equal(run.Encounters[^2].Room.Depth, run.Encounters[^1].Room.Depth);
        foreach (bool ascii in new[] { false, true })
        {
            var inspect = new ScriptedTerminal("w", "", "0", "s", "0") { Width = 42, Height = 16, Ascii = ascii };
            int decisions = run.History.Count;
            Chronicle.Open(run, new Menu(inspect));
            Assert.Equal(0, inspect.Remaining);
            Assert.Contains("Возврат", inspect.Frames[1]);
            Assert.Contains("потрачена одна молитва", inspect.Frames[1]);
            Assert.DoesNotContain("добыча вылазки утрачена", inspect.Frames[1]);
            Assert.Contains("в бою", inspect.Frames[^1]);
            if (ascii) Assert.DoesNotContain('◆', inspect.Frames[0]);
            Assert.Equal(decisions, run.History.Count);
        }
        Assert.Equal(Prayer.None, run.Battle!.Prayer);
    }

    [Fact]
    public void RestrictedModesHaveNeitherAnExtraShopItemNorAnEntryPrompt()
    {
        foreach (var mode in new RunRules[] { new(RunMode.OneLife), new(RunMode.Challenge, ChallengeId.NoFlask),
                     new(RunMode.Challenge, ChallengeId.SelfReliant) })
        {
            var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 105, mode);
            var history = new Expedition(run.Hero.Class, run.Seed, Strategy.Tactical,
                Build.For(Ascendancy.Berserker), rules: mode).Play().History;
            foreach (var decision in history)
            {
                if (run.Depth == 5) break;
                Assert.True(run.Play(decision));
            }
            Assert.Equal(5, run.Depth);
            var menu = new ScriptedTerminal("6", "8", "0", "w", "w", "w", "w", "w", "e");
            new CampScreen(new Session(run, new Menu(menu), () => { })).Open();
            Assert.Equal(0, menu.Remaining);
            Assert.DoesNotContain(menu.Frames, f => f.Contains("молитв", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(Prayer.None, run.Battle!.Prayer);
        }
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void PartyLeaderProposesOneOwnersStockAndBothApproveTheSameTerms(int width, int height)
    {
        var run = PartyCampaignTests.AtlasStart();
        int payer = 1;
        var owner = run.Heroes[payer];
        owner.Gold = 1000;
        var board = new PartyBoard();
        var purchase = Assert.Single(board.Choices(run, payer, section: "shop"), c => c.Id == "prayer:Protection");
        Assert.Contains("О защите", purchase.Label);
        Assert.True(run.Play(payer, purchase.Decision));
        Assert.Equal(1, owner.Count(Prayer.Protection));
        Assert.Equal(0, run.Heroes[0].Count(Prayer.Protection));
        Assert.DoesNotContain(board.Choices(run, payer, section: "shop"), c => c.Id == purchase.Id);

        var order = new Decision.Venture(District.Foundry, true) { Prayer = Prayer.Protection };
        var proposal = new PartyDecision.Propose(run.Leader, order, payer);
        var entry = Assert.Single(board.Choices(run, run.Leader), c => c.Decision == proposal);
        Assert.DoesNotContain(board.Choices(run, payer), c => c.Id == entry.Id);
        Assert.Contains(board.Preview(run, run.Leader, entry)!, line => line.Contains("запас 1 → 0"));
        Assert.True(run.Play(run.Leader, entry.Decision));
        foreach (int seat in new[] { run.Leader, payer })
        {
            Assert.Contains(board.Describe(run, seat), line => line.Contains("запас 1 → 0"));
            var view = PartyCampView.Build(run, seat);
            var frame = Layout.Render(view, 0, 0, width, height, false);
            Assert.Contains("О защите", frame.Text);
            Assert.Contains("Герой 2", frame.Text);
        }
        Assert.True(run.Play(payer, new PartyDecision.Decline(payer, run.Pending!.Number)));
        Assert.Equal(1, owner.Count(Prayer.Protection));
        Assert.True(run.Play(run.Leader, entry.Decision));
        foreach (var seat in run.Pending!.Required)
            Assert.True(run.Play(seat, new PartyDecision.Confirm(seat, run.Pending!.Number)));
        Assert.Equal(0, owner.Count(Prayer.Protection));
        var field = PartyBattleView.Build(run.Battle!, payer);
        Assert.Contains(field.Details(0), line => line.Text.Contains("О защите"));
        Assert.Contains(field.Details(0), line => line.Text.Contains("герой 2"));
    }
}

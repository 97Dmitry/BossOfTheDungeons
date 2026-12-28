using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class SharedTreeScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void EveryHeroCanBrowseAllThirtyGroupsFromLevelOne(int width, int height)
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Весна", kind, 37);
            var terminal = Open(run, width, height, "d", "d", "d", "d", "6", "d", "0", "q");
            Assert.Contains("Общие таланты", terminal.Frames[0]);
            Assert.Contains("←→ раздел", terminal.Frames[0]);
            Assert.Contains("R сброс", terminal.Frames[0]);
            for (int i = 0; i < Talents.Branches.Length; i++)
            {
                var branch = Talents.Branches[i];
                Assert.Contains($"{i % 6 + 1} {branch.Name}", terminal.Frames[i / 6]);
            }
            Assert.Contains(Talents.Branches[^1].Name, terminal.Frames[5]);
            Assert.Contains(Talents.Branches[0].Name, terminal.Frames[6]);
            Assert.Contains("1/5", terminal.Frames[7]);
            Assert.Empty(run.History);
            Assert.Equal(1, run.Hero.Points);
            var first = Talents.Branches[7];
            Assert.True(run.Play(new Decision.Learn(first.Root)));
            var camp = new CampScreen(new Session(run, new Menu(terminal), () => { })).Build();
            string preview = Layout.Render(camp, 2, 0, width, height, false).Text;
            Assert.Contains($"{first.Name} · 1/4", preview);
        }
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void PurchasedFireballShowsComputedImpactBeforeSpendingAndExplainsTheFork(int width)
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Warrior, 37);
        var hero = run.Hero;
        hero.GainExperience(200);
        Assert.True(run.Play(new Decision.BuySkill(SkillId.FireBall)));
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.FireBall)));
        SkillPlan Plan() => SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        var start = Plan();
        var opening = Open(run, width, 16, "d", "2", "]", "]", "]", "1", "q");
        var hit = Plan();
        Assert.Contains($"Огненный шар: {start.Hit} → {hit.Hit}", string.Join('\n', opening.Frames));
        var heat = Open(run, width, 16, "d", "2", "]", "]", "]", "2", "q");
        var burn = Plan();
        Assert.True(burn.Hit > hit.Hit);
        Assert.Contains($"Огненный шар: {hit.Hit} → {burn.Hit}", string.Join('\n', heat.Frames));
        var fork = Open(run, width, 16, "d", "2", "s", "4", "2", "5", "1", "q");
        Assert.Contains("Исключит: Ровное пламя", fork.Frames[2]);
        Assert.Contains("Исключит: Огненный след", fork.Frames[3]);
        Assert.Contains($"{Labels.Cost(burn)} → {Labels.Cost(Plan())}", fork.Frames[4]);
        Assert.Contains("Исключит: Погребальный костёр", fork.Frames[5]);
        Assert.Equal(5, run.History.Count);
        Assert.True(Plan().Area);
        var lance = Open(run, width, 16, "d", "2", "5", "2", "q");
        Assert.Contains($"Огненный шар: {burn.Hit} → {Plan().Hit}", lance.Frames[3]);
        Assert.Contains("Исключит: Погребальный костёр", lance.Frames[3]);
        Assert.True(Plan().Area);
        Assert.True(hero.Has(Talent.FireLance));
        Assert.False(hero.Has(Talent.Pyre));
    }

    [Fact]
    public void ResetRefundsAllGroupsTogetherAndRequiresConfirmation()
    {
        var run = Campaign.Start("Снег", CharacterClassEnum.Ranger, 19);
        var hero = run.Hero;
        hero.GainExperience(48);
        Assert.True(run.Play(new Decision.Learn(Talent.Vigor)));
        Assert.True(run.Play(new Decision.Learn(Talent.Archer)));
        int gold = hero.Gold;
        var terminal = Open(run, 42, 16, "к", "1", "q");
        Assert.Contains("2 очк", terminal.Frames[1]);
        Assert.Equal(2, hero.Learned.Count);
        Assert.Equal(gold, hero.Gold);
        Open(run, 42, 16, "r", "2", "q");
        Assert.Equal(gold - hero.RefundCost, hero.Gold);
        Assert.Empty(hero.Learned);
        Assert.Equal(hero.Level, hero.Points);
        Assert.IsType<Decision.Refund>(run.History[^1]);
    }

    [Fact]
    public void HandbookPyromancerPreviewShowsBothTheHitAndTheBurnBeforeSpending()
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var terminal = Open(run, 120, 36, "d", "2", "q");
        Assert.Contains("Пиромант", terminal.Frames[^1]);
        Assert.Contains("Огненный шар: 18 → 22 · поджог 5 → 6/ход", terminal.Frames[^1]);
        Assert.Equal(1, run.Hero.Points);
        Assert.Empty(run.History);
    }

    [Fact]
    public void WarningsFollowTheActiveLoadoutAndDoNotPreventInvesting()
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(600);
        Assert.True(run.Play(new Decision.Link(Support.Brutality, SkillId.FireBall)));
        var blocked = Open(run, 42, 16, "d", "d", "2", "1", "q");
        Assert.Contains("Добавьте поджог", blocked.Frames[3]);
        Assert.True(run.Play(new Decision.Unlink(Support.Brutality)));
        Assert.Null(TalentScreen.Caution(hero, Talent.Tinder));
        Assert.True(run.Play(new Decision.BuySkill(SkillId.Sunder)));
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.Sunder)));
        Assert.NotNull(TalentScreen.Caution(hero, Talent.Tinder));
        Assert.NotNull(TalentScreen.Caution(hero, Talent.Shieldcraft));
        Assert.NotNull(TalentScreen.Caution(hero, Talent.Rejoinder));
        Assert.Single(hero.Learned);
    }

    private static ScriptedTerminal Open(Campaign run, int width, int height, params string[] input)
    {
        var terminal = new ScriptedTerminal(input) { Width = width, Height = height };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        Assert.Equal(0, terminal.Remaining);
        return terminal;
    }
}

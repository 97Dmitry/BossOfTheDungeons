using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PersonalTreeScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void AllThreePersonalBranchesAreVisibleFromLevelOne(int width, int height)
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Весна", kind, 37);
            var terminal = Open(run, width, height, "7", "d", "d", "0", "q");
            Assert.Contains("1–6", terminal.Frames[0]);
            Assert.Contains("7–9", terminal.Frames[0]);
            Assert.Contains("R сброс", terminal.Frames[0]);
            int index = 0;
            foreach (var branch in Talents.Personal(kind))
            {
                Assert.Contains($"{7 + index} {branch.Name}", terminal.Frames[0]);
                Assert.Contains(branch.Name, terminal.Frames[++index]);
                Assert.Contains(Talents.Describe(branch.Root).Name, terminal.Frames[index]);
            }
            Assert.Empty(run.History);
            Assert.Equal(1, run.Hero.Points);
            var first = Talents.Personal(kind)[0];
            Assert.True(run.Play(new Decision.Learn(first.Root)));
            var camp = new CampScreen(new Session(run, new Menu(terminal), () => { })).Build();
            string preview = Layout.Render(camp, 2, 0, width, height, false).Text;
            foreach (var branch in Talents.Personal(kind))
                Assert.Contains($"{branch.Name} · {(branch == first ? 1 : 0)}/4", preview);
        }
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void FireballShowsComputedImpactBeforeSpendingAndExplainsTheFork(int width)
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(200);
        SkillPlan Plan() => SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        var start = Plan();
        var opening = Open(run, width, 16, "7", "1", "q");
        var hit = Plan();
        Assert.Contains($"Удар {start.Hit} → {hit.Hit}", opening.Frames[1]);
        var heat = Open(run, width, 16, "7", "2", "q");
        var burn = Plan();
        Assert.Contains($"поджог {hit.Power(Status.Burn)} → {burn.Power(Status.Burn)}", heat.Frames[1]);
        var fork = Open(run, width, 16, "7", "s", "4", "2", "5", "1", "q");
        Assert.Contains("Исключит: Фитиль", fork.Frames[1]);
        Assert.Contains("Исключит: Огненный след", fork.Frames[2]);
        Assert.Contains($"Мана {burn.Cost} → {Plan().Cost}", fork.Frames[2]);
        Assert.Contains("Исключит: Погребальный костёр", fork.Frames[4]);
        Assert.Contains("все цели → одна цель", fork.Frames[4]);
        Assert.Equal(3, run.History.Count);
        Assert.True(Plan().Area);
        var lance = Open(run, width, 16, "7", "5", "2", "q");
        Assert.Contains($"Удар {burn.Hit} → {Plan().Hit}", lance.Frames[1]);
        Assert.Contains($"Удар {burn.Hit} → {Plan().Hit}", lance.Frames[2]);
        Assert.Contains("Исключит: Погребальный костёр", lance.Frames[2]);
        Assert.Contains("все цели → одна цель", lance.Frames[2]);
        Assert.False(Plan().Area);
        Assert.True(hero.Has(Talent.FireLance));
        Assert.False(hero.Has(Talent.Pyre));
    }

    [Fact]
    public void ResetRefundsSharedAndPersonalPointsTogetherAndRequiresConfirmation()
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
    public void ARemovedSkillAndSuppressedAilmentsWarnBeforeLearning()
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(600);
        Assert.True(run.Play(new Decision.Learn(Talent.Spark)));
        Assert.True(run.Play(new Decision.Link(Support.Brutality, SkillId.FireBall)));
        var blocked = Open(run, 42, 16, "7", "q");
        Assert.Contains("Подавлены состояния", blocked.Frames[1]);
        Assert.True(run.Play(new Decision.BuySkill(SkillId.Sunder)));
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.Sunder)));
        var inactive = Open(run, 42, 16, "7", "q");
        Assert.Contains("Нет в активном наборе", inactive.Frames[1]);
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

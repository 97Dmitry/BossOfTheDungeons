namespace BossOfTheDungeons.Tests.Interface;

public sealed class SharedTreeScreenTests
{
    [Fact]
    public void HandbookMageCanCompareBothKeystonesBeforeSpendingTheFourthPoint()
    {
        const string first = "1 3 Искра 1 1 2 1 4 2 2 1";
        const string second = "1 1 2 2 5 2 1";
        const string third = "1 1 2 4 2 5 f 2 5 2 5 2 1";
        const string tree = "3 d d 7 1 2 3 2 s q";
        var terminal = new ScriptedTerminal($"{first} {second} {third} {tree}".Split(' ')) { Width = 120, Height = 36 };
        Assert.Equal(0, new Game(new Menu(terminal), null, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Огонь и яд", terminal.Frames[^2]);
        Assert.Matches(@"Без поджога 17, по\s+горящей цели 31", terminal.Frames[^2]);
        Assert.Contains("вместо поджога — яд", terminal.Frames[^1]);
        Assert.Contains("Очки: 1", terminal.Frames[^1]);
    }

    [Theory]
    [InlineData(Talent.MagicToFire)]
    [InlineData(Talent.BurnToPoison)]
    public void ComparingAFinalShowsItsCostAndMatchesBothSkillSheets(Talent final)
    {
        var hero = Campaign.Start("Искра", CharacterClassEnum.Mage, 37).Hero;
        hero.GainExperience(10000);
        foreach (var talent in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.FractureIgnition })
            Assert.True(hero.Learn(talent));
        var before = hero.Stats();
        var candidate = hero.PreviewTalents(hero.Learned.Append(final));
        var preview = new Panel();
        GearInfo.CompareBuild(preview, hero, candidate, before, candidate.Stats(), []);
        Assert.False(hero.Has(final));
        Assert.True(hero.Learn(final));
        var fire = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        var panel = new Panel();
        SkillInfo.Append(panel, hero, fire);
        if (final == Talent.MagicToFire)
        {
            string ranges = $"Магия → огонь. Без поджога {fire.HitPower(false)}, по горящей цели {fire.HitPower(true)}";
            Assert.Contains(preview, line => line.Text.Contains(ranges));
            Assert.Contains(panel, line => line.Text == ranges);
        }
        else
        {
            Assert.Contains(preview, line => line.Text.Contains("вместо поджога — яд"));
            Assert.Contains(panel, line => line.Text.Contains("Удары ×0,8. Вместо поджога — доза яда."));
            Assert.Contains(panel, line => line.Text.Contains($"яд {fire.Power(Status.Poison)}/такт"));
        }
        Assert.Equal(before, hero.Stats());
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void EveryHeroCanBrowseEveryGroupFromLevelOne(int width, int height)
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Весна", kind, 37);
            int[] sizes = [6, 6, 7, 7, 6, .. Enumerable.Repeat(5, 8)];
            var terminal = Open(run, width, height, [.. Enumerable.Repeat("d", sizes.Length - 1), "5", "d", "0", "q"]);
            Assert.Contains("Общие таланты", terminal.Frames[0]);
            Assert.Contains("←→ раздел", terminal.Frames[0]);
            Assert.Contains("R сброс", terminal.Frames[0]);
            int index = 0, section = 0;
            foreach (int count in sizes)
            {
                Assert.Contains($"1–{count}", terminal.Frames[section]);
                for (int number = 1; number <= count; number++)
                    Assert.Contains($"{number} {Talents.Branches[index++].Name}", terminal.Frames[section]);
                section++;
            }
            Assert.Equal(Talents.Branches.Length, index);
            Assert.Contains(Talents.Branches[^1].Name, terminal.Frames[^3]);
            Assert.Contains(Talents.Branches[0].Name, terminal.Frames[^2]);
            Assert.Contains("1/13", terminal.Frames[^1]);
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
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void SeventhGroupKeepsItsPlaceAcrossBothSectionBoundaries(int width, int height)
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 7);
        var terminal = Open(run, width, height, "d", "d", "7", "a", "d", "d", "a", "0", "enter", "1", "q");
        var frames = terminal.Frames;
        Assert.Contains("Состояния · 7/7", frames[3]);
        Assert.Contains("Сочетания состояний", frames[4]);
        Assert.Contains("Огонь и яд", frames[5]);
        Assert.Contains("Способы атаки · 1/7", frames[6]);
        Assert.Contains("Огонь и яд", frames[9]);
        Assert.True(run.Hero.Has(Talent.WeaponSparks));
        Assert.Single(run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void InitiativeFollowsReactionsBeforeEquipmentAndCanBeReachedFromEitherSide(int width, int height)
    {
        var run = Campaign.Start("Ветер", CharacterClassEnum.Thief, 7);
        var terminal = Open(run, width, height, "d", "d", "7", "d", "0", "7", "a", "d", "d", "a", "1", "q");
        var frames = terminal.Frames;
        Assert.Contains("Состояния · 7/7", frames[3]);
        Assert.Contains("Способы атаки · 1/7", frames[4]);
        Assert.Contains("Способы атаки · 7/7", frames[6]);
        Assert.Contains("Реакции", frames[7]);
        Assert.Contains("Инициатива", frames[8]);
        Assert.Contains("Бой со щитом", frames[9]);
        Assert.True(run.Hero.Has(Talent.Fleet));
        Assert.Single(run.History);
        Assert.Equal(11.3f, run.Hero.Stats().Initiative);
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
        Assert.Contains("Огненный шар: 18 → 22 · поджог 5 → 6/такт", terminal.Frames[^1]);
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
        Assert.Null(TalentPreview.Caution(hero, Talent.Tinder));
        Assert.True(run.Play(new Decision.BuySkill(SkillId.Sunder)));
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.Sunder)));
        Assert.NotNull(TalentPreview.Caution(hero, Talent.Tinder));
        Assert.NotNull(TalentPreview.Caution(hero, Talent.Shieldcraft));
        Assert.NotNull(TalentPreview.Caution(hero, Talent.Rejoinder));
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

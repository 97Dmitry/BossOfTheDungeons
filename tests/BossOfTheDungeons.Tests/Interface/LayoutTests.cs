using BossOfTheDungeons.Tests.Battles;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class LayoutTests
{
    [Theory]
    [InlineData(42, 16, "Выбор класса")]
    [InlineData(75, 16, "Кто спустится к собору?")]
    [InlineData(76, 16, "Кто спустится к собору?")]
    [InlineData(120, 36, "Кто спустится к собору?")]
    public void FirstChapterExplainsProgressAndReturnsToTheSameClass(int width, int height, string heading)
    {
        var terminal = new ScriptedTerminal("?", "0", "enter") { Width = width, Height = height };
        const int shadow = (int)CharacterClassEnum.Shadow;
        Assert.Equal(shadow, new Menu(terminal).Choose(TitleScreen.Classes(int.MinValue), shadow));
        Assert.Contains(heading, terminal.Frames[0]);
        Assert.Contains("Двойной удар", terminal.Frames[0]);
        Assert.Contains("Первый поход", terminal.Frames[1]);
        Assert.Contains("Enter/Esc", terminal.Frames[1]);
        Assert.Contains("В кампании 16 этажей. Чтобы пройти", terminal.Frames[1]);
        Assert.Contains("этаж, выиграйте один бой.", terminal.Frames[1]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[2]);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(80, 24)]
    [InlineData(100, 26)]
    [InlineData(160, 50)]
    public void FramesFitWithoutScrollingTheTerminalOrWrappingTheLastColumn(int width, int height)
    {
        var run = Campaign.Start("Ярослав-Долгорукий", CharacterClassEnum.Shadow, int.MinValue);
        var camp = new CampScreen(new Session(run, new Menu(new ScriptedTerminal()), () => { }));
        Page[] pages = [TitleScreen.Start(null, null, false), TitleScreen.Start(run, run.Seed, true),
            TitleScreen.Classes(run.Seed), camp.Build() with { Notice = "Ошибка автосохранения" }];
        foreach (var page in pages)
            for (int i = 0; i < page.Options.Count; i++)
            {
                var frame = Layout.Render(page, i, 0, width, height, false);
                var lines = frame.Text.Split('\n');
                Assert.Equal(Math.Min(46, height), lines.Length);
                Assert.All(lines, line => Assert.InRange(line.Length, 1, width - frame.Left - 1));
                Assert.Single(lines, line =>
                {
                    int pos = line.IndexOf('▸');
                    return pos >= 0 && line[(pos + 1)..].TrimStart().StartsWith($"{i + 1} ", StringComparison.Ordinal);
                });
                Assert.DoesNotContain('\u001b', frame.Text);
                var indexed = Layout.Render(page, i, 0, width, height, true);
                var rgb = Layout.Render(page, i, 0, width, height, true, trueColor: true);
                Assert.Contains("\u001b[48;5;", indexed.Text);
                Assert.Contains("\u001b[38;2;", rgb.Text);
                Assert.Equal(StripColors(indexed.Text), StripColors(rgb.Text));
                Assert.Equal(WithoutShading(frame.Text), WithoutShading(StripColors(indexed.Text)));
            }
    }

    [Theory]
    [InlineData(80, 24, 0, 0)]
    [InlineData(147, 46, 0, 0)]
    [InlineData(190, 56, 22, 5)]
    [InlineData(191, 57, 22, 5)]
    public void LargeWindowsCenterTheSceneWithoutPaddingItsRows(int width, int height, int left, int top)
    {
        var page = TitleScreen.Start(null, 37, false);
        var frame = Layout.Render(page, 0, 0, width, height, false);
        Assert.Equal((left, top), (frame.Left, frame.Top));
        var rows = frame.Text.Split('\n');
        Assert.Equal(Math.Min(height, 46), rows.Length);
        Assert.All(rows, row => Assert.Equal(Math.Min(width - 1, 146), row.Length));
    }

    [Fact]
    public void MinimumSizeStillShowsThreeThreatsAllWoundsAndScrollControls()
    {
        var hero = Arena.Hero(CharacterClassEnum.Mage);
        var battle = Battle.Begin(hero, new Dungeon(23, Route.Altar,
            [Hazard.Vitality, Hazard.Miasma, Hazard.Shackles],
            [Arena.Foe(EnemyKind.Bear, 2231, 200), Arena.Foe(EnemyKind.Leech, 1410, 170),
                Arena.Foe(EnemyKind.Chimera, 1320, 165)]))
        with
        { HeroReadiness = Initiative.Threshold };
        foreach (var effect in Enum.GetValues<Status>()) battle.Wounds.Apply(effect, 10, 3);
        var view = new BattleView(hero, battle, 42, 0);
        var page = view.Build() with { Notice = "Ошибка автосохранения" };
        var frame = Layout.Render(page, 0, 0, 42, 16, false);
        var rows = frame.Text.Split('\n');
        Assert.Equal(16, rows.Length);
        Assert.All(rows, row => Assert.InRange(row.Length, 1, 41));
        Assert.All(rows.Skip(1).Take(page.Header.Count), line => Assert.DoesNotContain("…  │", line));
        Assert.Contains("Заряд 0/6", rows[2]);
        foreach (var effect in Enum.GetValues<Status>())
            Assert.Contains(Labels.StatusName(effect), rows[4]);
        for (int i = 0; i < battle.Enemies.Count; i++)
        {
            var enemy = battle.Enemies[i];
            Assert.Contains($"{enemy.Health} → {Labels.Readiness(enemy)}", rows[5 + i]);
        }
        Assert.Contains("←→ цель", rows[^1]);
        Assert.Contains("[ ]", rows[^1]);
        Assert.True(frame.MaxScroll > 0);
    }

    [Fact]
    public void FullActionBarAndHazardStillLeaveSpaceForBothSidesAtEightyByTwentyFour()
    {
        var hero = Arena.Hero();
        hero.GainExperience(1000);
        hero.Study(SkillId.FireBall);
        Assert.True(hero.SetSkill(2, SkillId.FireBall));
        var start = Battle.Begin(hero, new Dungeon(5, Route.Treasury, [Hazard.Miasma],
            [Arena.Foe(), Arena.Foe(EnemyKind.Viper, life: 120), Arena.Foe(EnemyKind.Bear)]))
        with
        { HeroReadiness = Initiative.Threshold };
        var last = Arena.Play(hero, start, Command.Guard);
        var battle = last.Next;
        var view = new BattleView(hero, battle, 17, 1, new PlayedTurn(start, Command.Guard, last));
        var page = view.Build();
        Assert.Equal(8, page.Options.Count);
        var projected = Arena.Preview(hero, battle, view.Commands[1]).Next;
        var frame = Layout.Render(page, 1, 0, 80, 24, true, trueColor: true);
        var text = StripColors(frame.Text);
        var lines = text.Split('\n');
        Assert.Contains("Миазмы", lines[1]);
        Assert.Contains("▸ " + battle.Enemies[1].Name, lines[2]);
        Assert.Contains('▒', lines[3]);
        Assert.Contains("╳", text);
        Assert.Contains("Разбор боя", text);
        Assert.Contains($"Жизнь {battle.Life} → {projected.Life}", text);
        Assert.Contains($"{battle.Enemies[1].Health} → {projected.Enemies[1].Health}", text);
        Assert.Contains("←→ цель", lines[^1]);
        Assert.Equal(120, battle.Enemies[1].Health);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 24)]
    [InlineData(100, 26)]
    public void TargetChangeAndResizeDoNotAlterTheBattleOrSpendAnAction(int width, int height)
    {
        var hero = Arena.Hero();
        var fight = Arena.Fight(hero, Arena.Foe(), Arena.Foe(EnemyKind.Bear));
        var view = new BattleView(hero, fight, 17, 0);
        Frame Render() => Layout.Render(view.Build(), 1, 0, width, height, false);
        var first = Render();
        view.Adjust(1, 1);
        var second = Render();
        Assert.NotEqual(first.Text, second.Text);
        Assert.Contains("▸ " + fight.Enemies[1].Name, second.Text);
        Assert.Contains("ПРОГНОЗ", second.Text);
        Assert.Contains("Жизнь", second.Text);
        Assert.Equal(1, fight.Round);
        Assert.All(fight.Enemies, enemy => Assert.Equal(enemy.MaxHealth, enemy.Health));
        view.Adjust(1, 1);
        Assert.Equal(first, Render());
    }

    [Fact]
    public void ScoutingShowsInitialReadinessAndBattleShowsTheCurrentClock()
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Mage, 37);
        var camp = new CampScreen(new Session(run, new Menu(new ScriptedTerminal()), () => { }));
        var atlas = Layout.Render(camp.Build(), 0, 0, 120, 36, false).Text;
        Assert.Contains("ИНИЦИАТИВА ВРАГОВ", atlas);
        Assert.DoesNotContain("ПЕРВЫЙ ХОД ВРАГОВ", atlas);
        var opening = run.Scout(Route.Shelter);
        Assert.Empty(run.History);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var battle = run.Battle!;
        var page = new BattleView(run.Hero, battle, run.Seed, 0).Build();
        var fight = Layout.Render(page, 0, 0, 120, 36, false).Text;
        for (int i = 0; i < battle.Enemies.Count; i++)
        {
            var enemy = battle.Enemies[i];
            Assert.Equal(opening.Enemies[i].Kind, enemy.Kind);
            Assert.Contains(enemy.Name, atlas);
            Assert.Contains(TacticalInfo.Readiness(opening.Enemies[i].Initiative, 0), atlas);
            Assert.Contains(TacticalInfo.Readiness(enemy.Initiative, enemy.Readiness), fight);
        }
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(76, 20)]
    [InlineData(120, 36)]
    public void PreviousOutcomeKeepsLifeAndAbsorbedDamageSeparateFromTheNewForecast(int width, int height)
    {
        var hero = Arena.Hero();
        var before = Arena.Fight(hero, Arena.Foe(), Arena.Foe(EnemyKind.Viper));
        before.Barrier = 4;
        var command = Command.Attack(SkillId.SteelStrike);
        var forecast = Arena.Play(hero, before, command);
        var after = forecast.Next;
        int loss = before.Life - after.Life;
        Assert.True(loss > 0);
        Assert.Equal(0, after.Barrier);
        var view = new BattleView(hero, after, 17, 0, new PlayedTurn(before, command, forecast));
        string Result(int choice)
        {
            var frame = Layout.Render(view.Build(), choice, 0, width, height, false);
            Assert.Contains("ПРОГНОЗ", frame.Text);
            return Assert.Single(frame.Text.Split('\n'), line => line.Contains("Итог:"));
        }
        string actual = Result(0);
        Assert.Contains($"врагам −{forecast.DamageTo(0)}", actual);
        Assert.Contains($"−{loss}  ", actual);
        Assert.Contains("−4", actual);
        view.Adjust(0, 1);
        Assert.Equal(actual, Result(3));
    }

    [Fact]
    public void FullHealthFlaskShowsTheActualEffectsInThePreviewAndResult()
    {
        var hero = Arena.Hero();
        Assert.True(hero.Infuse(Infusion.Rust, 4));
        var before = Arena.Fight(hero, Arena.Foe(), Arena.Foe(EnemyKind.Viper));
        before.Wounds.Apply(Status.Poison, 1, 2);
        var view = new BattleView(hero, before, 17, 0);
        var flask = Array.IndexOf(view.Commands, Command.Flask);
        var preview = Layout.Render(view.Build(), flask, 0, 42, 16, false).Text;
        Assert.Contains("снято 1 · излом ×2", preview);
        Assert.Contains("без траты хода", preview);
        Assert.Single(before.Wounds.Active);

        var forecast = Arena.Play(hero, before, Command.Flask);
        var next = new BattleView(hero, forecast.Next, 17, 0, new PlayedTurn(before, Command.Flask, forecast));
        foreach (int width in new[] { 42, 76, 120 })
        {
            var frame = Layout.Render(next.Build(), 0, 0, width, 16, false);
            var result = Assert.Single(frame.Text.Split('\n'), row => row.Contains("Итог:"));
            Assert.Contains("Фляга", result);
            Assert.Contains("снято 1", result);
            Assert.Contains("излом ×2", result);
            Assert.DoesNotContain("жизнь 0", result);
        }
    }

    [Fact]
    public void AshSummaryUsesTheActualBarrierGainAfterTheCap()
    {
        var hero = Arena.Hero();
        Assert.True(hero.Infuse(Infusion.Ash, 12));
        var before = Arena.Fight(hero, Arena.Foe());
        before.Barrier = hero.Stats().Life * 60 / 100 - 2;
        before.Enemies[0].Effects.Apply(Status.Burn, 8, 2);
        var turn = Arena.Play(hero, before, Command.Flask);
        Assert.Equal("погашено 1 · барьер +2", BattleLog.FlaskChanges(turn));
    }

    [Fact]
    public void MovingEmbersDoNotMoveLabelsOrChangeTheNextRoom()
    {
        var run = Campaign.Start("Грач", CharacterClassEnum.Warrior, 37);
        var camp = new CampScreen(new Session(run, new Menu(new ScriptedTerminal()), () => { }));
        var page = camp.Build();
        Assert.True(page.Animated);
        string[] Rows(int phase) => Layout.Render(page, 0, 0, 100, 26, false, phase: phase).Text.Split('\n');
        var first = Rows(0);
        var next = Rows(1);
        Assert.NotEqual(first, next);
        for (int i = 0; i < first.Length; i++)
            for (int x = 0; x < first[i].Length; x++)
            {
                if (first[i][x] == next[i][x]) continue;
                Assert.InRange(i, 5, 14);
                Assert.InRange(x, 18, 36);
                Assert.False(char.IsLetterOrDigit(first[i][x]) || char.IsLetterOrDigit(next[i][x]));
            }
        Assert.Equal(first, Rows(0));
        Assert.Empty(run.History);
    }

    [Fact]
    public void SimpleGlyphsKeepRussianTextAndReadableNavigationAcrossScenes()
    {
        var run = Campaign.Start("Ирга", CharacterClassEnum.Shadow, 37);
        var camp = new CampScreen(new Session(run, new Menu(new ScriptedTerminal()), () => { }));
        var first = camp.Build();
        var fight = Arena.Fight(run.Hero, Arena.Foe(), Arena.Foe(EnemyKind.Bear));
        fight = Combat.Open(run.Hero, fight, 37);
        var battle = new BattleView(run.Hero, fight, 37, 1).Build();
        Page[] pages = [TitleScreen.Start(null, 37, false), TitleScreen.Classes(37), first, battle];
        foreach (var page in pages)
        {
            var text = Layout.Render(page, 0, 0, 100, 26, false, ascii: true).Text;
            Assert.All(text, c => Assert.True(c is '\n' or >= ' ' and <= '~' or >= '\u0400' and <= '\u052F'));
            Assert.Contains(text.Split('\n'), line => line.Contains('>') &&
                line[(line.IndexOf('>') + 1)..].TrimStart().StartsWith("1 ", StringComparison.Ordinal));
            Assert.Contains(page.Options[0].Label, text);
        }
        var simple = Layout.Render(battle, 0, 0, 42, 16, false, ascii: true).Text;
        Assert.Contains("<> цель", simple);
        Assert.Contains("Жизнь", simple);
    }

    [Fact]
    public void SpriteWidthAndPlacementAreIndependentOfSourceLineEndings()
    {
        var unix = new Sprite("+.#\n.oo");
        var windows = new Sprite("+.#\r\n.oo");
        Assert.Equal(3, windows.Width);
        var expected = new Canvas(3, 1, false);
        var actual = new Canvas(3, 1, false);
        unix.Paint(expected, 1, 0, Tone.Gold, Tone.Paper);
        windows.Paint(actual, 1, 0, Tone.Gold, Tone.Paper);
        Assert.Equal(expected.Encode(false, false, false), actual.Encode(false, false, false));
    }

    [Fact]
    public void TerminalDiagnosticsKeepFilenamesOnOneLineWithoutEscapeSequences()
    {
        string unsafeName = "архив/\u001b[2J\n\r\u009b\u202e\u2028\u2029.json";
        Assert.Equal("архив/�[2J������.json", Terminal.SafeText(unsafeName));
    }

    [Fact]
    public void NarrowViewportsDropArtButKeepActionsAndScrollableText()
    {
        var page = TitleScreen.Start(null, 37, false);
        var narrow = Layout.Render(page, 0, 0, 42, 16, false);
        Assert.Contains("Новый поход", narrow.Text);
        Assert.Contains("С О Б О Р   Б Е З Ы М Я Н Н Ы Х", narrow.Text);
        Assert.DoesNotContain('╷', narrow.Text);
        var wide = Layout.Render(page, 0, 0, 100, 24, false);
        Assert.Contains('╷', wide.Text);
        Assert.Contains("███", wide.Text);
        Assert.Contains("С  О  Б  О  Р     Б  Е  З  Ы  М  Я  Н  Н  Ы  Х", wide.Text);
        Assert.Contains("Четыре хранителя", wide.Text);
        Assert.Equal(0, wide.MaxScroll);
        Assert.Contains("42×16", Layout.Render(page, 0, 0, 41, 15, false).Text);
        Assert.Empty(Layout.Render(page, 0, 0, 0, 0, false).Text);
    }

    [Fact]
    public void ScrollingKeepsSelectedEntryAndNeverMutatesTheDescription()
    {
        var content = new Panel { "Начало", new string('я', 130), "Конец" };
        var options = Enumerable.Range(1, 25).Select(n => new Option($"Вещь {n}", Blocked: "Мало золота.")).ToArray();
        var page = new Page("Сумка", options, _ => content) { Header = new Panel { "Герой", "Золото 0" } };
        var first = Layout.Render(page, 24, 0, 42, 16, false);
        Assert.Contains("25/25", first.Text);
        Assert.Contains("Вещь 25", first.Text);
        Assert.Contains("Мало золота.", first.Text);
        Assert.Contains("↓", first.Text);
        Assert.True(first.MaxScroll > 0);
        var last = Layout.Render(page, 24, int.MaxValue, 42, 16, false);
        Assert.Contains("Конец", last.Text);
        Assert.DoesNotContain("Мало золота.", last.Text);
        Assert.Equal(first, Layout.Render(page, 24, 0, 42, 16, false));
        Assert.Equal(3, content.Count);
    }

    [Fact]
    public void EquipmentPreviewReflectsTheActualSkillPlanWithoutEquipping()
    {
        var run = Campaign.Start("Добрыня", CharacterClassEnum.Warrior, 2);
        var hero = run.Hero;
        var axe = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.TwoHanded, 5, ItemRate.Common, []);
        var before = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        var description = GearInfo.Compare(hero, axe, Slot.Weapon1);
        Assert.Equal(WeaponItemTypeEnum.OneHanded, hero.Inventory.Equipped[Slot.Weapon1].Weapon);
        hero.Inventory.Backpack.Add(axe);
        Assert.True(run.Play(new Decision.Equip(1, Slot.Weapon1)));
        var after = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        Assert.Contains(description, line => line.Text.Contains($"Стальной удар: {before.Hit} → {after.Hit}"));
        Assert.Contains(description, line => line.Text.Contains($"кровь {before.Power(Status.Bleed)} → {after.Power(Status.Bleed)}"));
    }

    // Half-colour art uses density in monochrome; all labels must stay exactly in place.
    private static string WithoutShading(string text) =>
        new(text.Select(c => "▀▄█▓▒░".Contains(c) ? '#' : c).ToArray());

    private static string StripColors(string text)
    {
        var parts = text.Split('\u001b');
        return parts[0] + string.Concat(parts.Skip(1).Select(part => part[(part.IndexOf('m') + 1)..]));
    }
}

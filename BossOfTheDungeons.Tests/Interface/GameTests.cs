using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GameTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-ui-");
    private SaveStore Store => new(Path.Combine(_directory.FullName, "run.json"));
    public void Dispose() => _directory.Delete(recursive: true);

    private List<string> Play(params string[] lines)
    {
        var terminal = new ScriptedTerminal(lines);
        Assert.Equal(0, new Game(new Menu(terminal), Store, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        return terminal.Frames;
    }

    // Keep the public keyboard walkthrough and its screenshots reproducible.
    [Fact]
    public void HandbookRunMatchesTheForecastAndCanBeReviewedWithoutChangingTheSave()
    {
        var frames = Play("1", "3", "Тарра", "3", "1", "1", "0", "4", "e",
            "1", "2", "2", "2", "1", "6", "c", "0", "0", "1", "", "s", "", "q");
        Assert.Contains(frames, frame => frame.Contains("Золото 54 · Цена 21 · Останется 33"));
        Assert.Contains("Жизнь 78 → 73", frames[^2]);
        Assert.Contains("Барьер 16 → 0", frames[^2]);
        Assert.Contains("Мана 10 → 7", frames[^2]);
        Assert.Contains("Заряд 0 → 3/6", frames[^2]);
        Assert.Contains("врагам −51", frames[^1]);

        var bytes = File.ReadAllBytes(Store.FilePath);
        var resumed = Play("1", "q");
        Assert.Contains("Итог: Огненный шар", resumed[^1]);
        var run = Store.Read()!;
        Assert.Equal(7, run.History.Count);
        Assert.Equal((54, 3), (run.Hero.Gold, run.Hero.Shards));
        var battle = run.Battle!;
        Assert.Equal((2, 2), (run.Depth, battle.Round));
        Assert.Equal((73, 0, 7, 3), (battle.Life, battle.Barrier, battle.Mana, battle.Charge));
        Assert.Equal([24, 30], battle.Enemies.Select(enemy => enemy.Health));

        var terminal = new ScriptedTerminal("2", "1", "4", "q");
        Chronicle.ReadOnly(run, new Menu(terminal));
        Assert.Contains("Вариант: Защита", terminal.Frames[^1]);
        Assert.Contains("Жизнь 78  ·  Барьер 11  ·  Мана 10", terminal.Frames[^1]);
        Assert.Equal(bytes, File.ReadAllBytes(Store.FilePath));

        var finish = Play("1", "2", "f", "2", "1", "q");
        Assert.Contains("Мана 4 → 1", finish[^4]);
        Assert.Contains("Мана 4 → 5", finish[^3]);
        Assert.Contains("Открыт этаж 3", finish[^2]);
        var camp = Store.Read()!;
        Assert.Equal(CampaignState.Camp, camp.State);
        Assert.Equal((3, 86, 71), (camp.Depth, camp.Hero.Health, camp.Hero.Gold));
    }

    [Fact]
    public void ContractCanBePreviewedFromScoutingAndSignedOnlyAfterConfirmation()
    {
        var run = EchoCheckpoint.Before();
        Store.Write(run);
        var preview = Play("1", "1", "с", "a", "1", "1", "0", "q");
        Assert.Contains(preview, f => f.Contains("Контракты Эха"));
        Assert.Contains(preview, f => f.Contains("Щит охотника"));
        Assert.Equal(run.History, Store.Read()!.History);
        var frames = Play("1", "c", "a", "1", "2", "с", "q");
        Assert.Contains("Ваш контракт", frames[^1]);
        Assert.Contains("Три тропы 0/3", frames[^1]);
        Assert.Contains("Щит охотника", frames[^1]);
        var signed = Store.Read()!;
        Assert.Equal(run.Hero.Shards - EchoContract.Price, signed.Hero.Shards);
        Assert.Equal(new Decision.Sign(ContractKind.Pilgrimage, Slot.Weapon2, WeaponItemTypeEnum.Shield),
            signed.Contract!.Order);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    public void ContractPromptShowsTheCostAndRiskWithoutScrolling(int width)
    {
        var run = EchoCheckpoint.Before();
        Store.Write(run);
        var terminal = new ScriptedTerminal("1", "c", "a", "2", "q") { Width = width, Height = 16 };
        Assert.Equal(0, new Game(new Menu(terminal), Store, 37).Run());
        var prompt = terminal.Frames[^1];
        Assert.Contains("Сухая чаша", prompt);
        Assert.Contains("50%", prompt);
        Assert.Contains("Щит", prompt);
        Assert.Contains($"Взнос {EchoContract.Price} оск. не возвращается.", prompt);
        Assert.Contains("Подписать", prompt);
        Assert.Equal(run.History, Store.Read()!.History);
    }

    [Fact]
    public void RepeatingAPassageNeedsConfirmationAndCancelLeavesTheSignatureIntact()
    {
        var run = EchoCheckpoint.Before();
        int start = run.History.Count;
        Assert.True(run.Play(new Decision.Sign(ContractKind.Pilgrimage, Slot.Belt)));
        foreach (var decision in EchoCheckpoint.Through(18).Skip(start)) Assert.True(run.Play(decision));
        Store.Write(run);
        var canceled = Play("1", "e", "1", "q");
        Assert.Contains("Повтор зала", canceled[^2]);
        Assert.Equal(run.History, Store.Read()!.History);
        var frames = Play("1", "e", "2", "q");
        Assert.Contains("Контракт сорван", frames[^1]);
        Assert.True(Store.Read()!.Battle!.Contract!.Broken);
    }

    [Fact]
    public void DrinkingDuringAbstinenceWarnsBeforeTheFreeAction()
    {
        var run = EchoCheckpoint.Before();
        Assert.True(run.Play(new Decision.Sign(ContractKind.Abstinence, Slot.Gloves)));
        Assert.True(run.Play(new Decision.Infuse(Infusion.Rust)));
        var route = Dungeon.Routes(17).First(r => !run.Scout(r).Hazards.Contains(Hazard.Drought));
        Assert.True(run.Play(new Decision.Enter(route)));
        Store.Write(run);
        var frames = Play("1", "6", "1", "q");
        Assert.Contains("сорвёт контракт", frames[^2]);
        Assert.Equal(run.History, Store.Read()!.History);
        Play("1", "6", "2", "q");
        var restored = Store.Read()!;
        Assert.True(restored.Contract!.Broken);
        Assert.Equal(run.Battle!.Flasks - 1, restored.Battle!.Flasks);
        Assert.Equal(run.Turns, restored.Turns);
    }

    [Fact]
    public void ForecastWarnsBeforeFallingBelowTheLifeThresholdAndDecliningDoesNotSpendATurn()
    {
        var run = EchoCheckpoint.Before();
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        Assert.True(run.Play(new Decision.Sign(ContractKind.Abstinence, Slot.Boots)));
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var attack = Command.Attack(SkillId.Basic);
        while (run.Battle is { } state)
        {
            var next = new Combat(run.Hero, state, run.Seed).Preview(attack)!.Next;
            if (next.Contract!.Broken)
            {
                Assert.True(next.Life > 0);
                break;
            }
            Assert.True(run.Play(new Decision.Act(attack)));
            if (run.Battle != null)
                attack = Command.Attack(SkillId.Basic, Enumerable.Range(0, state.Enemies.Count).First(i => next.Enemies[i].Alive));
        }
        Assert.NotNull(run.Battle);
        Store.Write(run);
        int minimum = EchoContract.MinimumLife(run.Hero.Stats().Life);
        var frames = Play("1", "1", "1", "q");
        Assert.Contains($"ниже порога ({minimum})", frames[1]);
        Assert.Contains("Сорвать контракт", frames[2]);
        Assert.Equal(run.History, Store.Read()!.History);
        Play("1", "1", "2", "q");
        var after = Store.Read()!;
        Assert.Equal(run.Turns + 1, after.Turns);
        Assert.True(after.LastTurn!.Next.Contract!.Broken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReviewingARecordedFlaskComparesTheFullRoundIfItWasPlayed(bool completed)
    {
        var run = EchoCheckpoint.Before();
        Assert.True(run.Play(new Decision.Sign(ContractKind.Abstinence, Slot.Gloves)));
        Assert.True(run.Play(new Decision.Infuse(Infusion.Rust)));
        var route = Dungeon.Routes(17).First(r => !run.Scout(r).Hazards.Contains(Hazard.Drought));
        Assert.True(run.Play(new Decision.Enter(route)));
        Assert.True(run.Play(new Decision.Act(Command.Flask)));
        if (completed) Assert.True(run.Play(new Decision.Act(Command.Guard)));
        var summary = new ScriptedTerminal("q");
        Chronicle.ReadOnly(run, new Menu(summary));
        Assert.Contains($"Ходов: {(completed ? 1 : 0)}  ·", Assert.Single(summary.Frames));

        var terminal = new ScriptedTerminal("1", "q");
        var review = new BattleReview(run, 17);
        Chronicle.Compare(review, review.Turns[0], new Menu(terminal));
        var comparison = terminal.Frames[^1];
        Assert.Contains(completed ? "Было: Фляга → Защита" : "Здесь прервана запись", comparison);
        Assert.Contains($"Жизнь {run.LastTurn!.Next.Life}  ·  Барьер {run.LastTurn.Next.Barrier}", comparison);
        Assert.Contains("Контракт сорван", comparison);
        Assert.Contains("Вариант:", comparison);
        Assert.Contains("Сухая чаша", comparison);
        Assert.Equal(completed ? 2 : 1, review.Turns.Count);
    }

    [Fact]
    public void StartInspectAndResumeTheSameTurnWithoutCommittingAPreview()
    {
        var first = Play("1", "1", "Бирюк", "3", "1", "1", "0", "1", "1", "2", "q");
        var run = Store.Read()!;
        Assert.True(run.Hero.Has(Talent.Vigor));
        Assert.Equal(2, run.Battle!.Round);
        Assert.Equal(3, run.History.Count);
        var resumed = Play("1", "s", "?", "0", "6", "0", "0", "q");
        Assert.Contains("Продолжить", resumed[0]);
        Assert.Contains("Итог: Стальной удар", resumed[2]);
        Assert.Equal(first[^1], resumed[2]);
        Assert.Contains("Полевой справочник", resumed[3]);
        Assert.Contains("Противники", resumed[5]);
        Assert.Contains("Бой · ход 2", resumed[^1]);
        Assert.Equal(run.History, Store.Read()!.History);
    }

    [Fact]
    public void TryingADifferentMoveInReviewNeverMakesItPartOfTheLiveBattle()
    {
        var frames = Play("1", "1", "Бирюк", "1", "1", "2", "7", "", "4", "0", "0", "0", "q");
        Assert.Contains(frames, f => f.Contains("ТОЛЬКО ПРОГНОЗ"));
        Assert.Contains(frames, f => f.Contains("Вариант: Защита"));
        var run = Store.Read()!;
        Assert.Equal(2, run.History.Count);
        Assert.False(run.Battle!.Guarded);
        Assert.Equal(2, run.Battle.Round);
    }

    [Fact]
    public void RetryStartsWithTheFallenHerosSeedAndAllowsChoosingAnotherClass()
    {
        var dead = new Expedition(CharacterClassEnum.Shadow, 7, Strategy.Basic).Play();
        Store.Write(dead);
        var frames = Play("1", "3", "2", "3", "Тарра", "q");
        Assert.Contains("Сид подземелья: 7", frames[0]);
        Assert.Contains("Повторить поход", frames[1]);
        Assert.Contains("Заменить поход", frames[2]);
        Assert.Contains("Сид: 7", frames[3]);
        var fresh = Store.Read()!;
        Assert.Equal(dead.Seed, fresh.Seed);
        Assert.Equal(CharacterClassEnum.Mage, fresh.Hero.Class);
        Assert.Empty(fresh.History);
    }

    [Fact]
    public void PostmortemReviewCannotChangeTheSavedOutcome()
    {
        var dead = new Expedition(CharacterClassEnum.Shadow, 7, Strategy.Basic).Play();
        Assert.Equal(CampaignState.Fallen, dead.State);
        Store.Write(dead);
        var original = File.ReadAllText(Store.FilePath);
        var frames = Play("1", "2", "", "", "1", "0", "0", "0", "0", "q");
        Assert.Contains("Разбор боёв", frames[2]);
        Assert.Contains("Сид: 7", frames[2]);
        Assert.Contains("Сравнение", frames[5]);
        Assert.Contains("Герой пал", frames[^1]);
        Assert.Equal(original, File.ReadAllText(Store.FilePath));
    }

    [Fact]
    public void CheckingAGuidedEscapeEvaluatesTheEnemyResponseWithoutRewinding()
    {
        var run = new Expedition(CharacterClassEnum.Shadow, 7, Strategy.Basic).Play();
        Store.Write(run);
        var original = File.ReadAllBytes(Store.FilePath);
        var frames = Play("1", "1", "1", "", "q");
        Assert.Contains("На последнем ходу можно было выжить", frames[1]);
        Assert.Contains("Фляга → Защита", frames[2]);
        Assert.Contains("После фляги", frames[3]);
        Assert.Contains("Вариант: Фляга → Защита", frames[4]);
        Assert.Contains("Жизнь 34", frames[4]);
        Assert.Equal(original, File.ReadAllBytes(Store.FilePath));
        Assert.Equal(CampaignState.Fallen, Store.Read()!.State);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(100, 25)]
    public void ComparingASecondStepShowsWhyTheSameSpellHasADifferentOutcome(int width, int height)
    {
        var run = new Expedition(CharacterClassEnum.Mage, 195, Strategy.Tactical,
            Build.For(Ascendancy.Elementalist)).Play();
        var history = run.History.ToArray();
        var terminal = new ScriptedTerminal("2", "", "w", "", "5", "2", "", "q") { Width = width, Height = height };
        Chronicle.ReadOnly(run, new Menu(terminal));
        Assert.Contains("Проверить ход 3", terminal.Frames[^3]);
        var frame = terminal.Frames[^1];
        Assert.Contains("ходы 2–3", frame);
        Assert.Contains("2: Грозовая пика → Ключник в цепях", frame);
        Assert.Contains("2: Защита", frame);
        Assert.Equal(2, frame.Split("3: Огненный шар → Ключник в цепях").Length - 1);
        Assert.Contains("Жизнь 0 ", frame);
        Assert.Contains("Жизнь 106 ", frame);
        Assert.Equal(CampaignState.Fallen, run.State);
        Assert.Equal(history, run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(100, 25)]
    public void GuidedReviewTargetsTheHeavyMoveAndCarriesInterruptsAcrossTwoRounds(int width, int height)
    {
        var run = new Expedition(CharacterClassEnum.Mage, 185, Strategy.Tactical,
            Build.For(Ascendancy.Elementalist)).Play();
        var terminal = new ScriptedTerminal("1", "", "", "q") { Width = width, Height = height };
        Chronicle.ReadOnly(run, new Menu(terminal));
        Assert.Contains("Срыв ВКЛ", terminal.Frames[^2]);
        Assert.Contains("×Молот", terminal.Frames[^2]);
        Assert.Contains("Срыв + Огненный шар", terminal.Frames[^1]);
        Assert.Contains("Ключник в цепях", terminal.Frames[^1]);
        Assert.Contains("Жизнь 188 ", terminal.Frames[^1]);
        Assert.DoesNotContain("Проверить ход", terminal.Frames[^1]);
        Assert.Equal(CampaignState.Fallen, run.State);

        var forced = new Expedition(CharacterClassEnum.Mage, 182, Strategy.Tactical,
            Build.For(Ascendancy.Elementalist)).Play();
        var second = new ScriptedTerminal("1", "d", "", "", "q") { Width = width, Height = height };
        Chronicle.ReadOnly(forced, new Menu(second));
        Assert.Contains("Срыв 0/1", second.Frames[^2]);
        Assert.Contains("ходы 2–3", second.Frames[^1]);
        Assert.Contains("2: Срыв + Огненный шар", second.Frames[^1]);
        Assert.Contains("3: Защита", second.Frames[^1]);
        Assert.Contains("Жизнь 292 ", second.Frames[^1]);
        Assert.DoesNotContain("Проверить ход", second.Frames[^1]);
        Assert.Equal(CampaignState.Fallen, forced.State);
    }

    [Fact]
    public void ReadOnlyReviewHasNoRetryAndDrinkingStillRequiresAMove()
    {
        var run = new Expedition(CharacterClassEnum.Shadow, 7, Strategy.Basic).Play();
        var terminal = new ScriptedTerminal("2", "", "", "5", "4", "q");
        var history = run.History.ToArray();
        Chronicle.ReadOnly(run, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("ТОЛЬКО ЧТЕНИЕ", terminal.Frames[0]);
        Assert.DoesNotContain("Повторить поход", terminal.Frames[0]);
        Assert.Contains("После фляги", terminal.Frames[^2]);
        Assert.Contains("Вариант: Фляга → Защита", terminal.Frames[^1]);
        Assert.Equal(history, run.History);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void LastRoundAndSuggestedSequenceRemainVisible(int width)
    {
        var dead = new Expedition(CharacterClassEnum.Shadow, 7, Strategy.Basic).Play();
        var page = DefeatScreen.Build(new BattleReview(dead, dead.Depth), false);
        var frame = Layout.Render(page, 0, 0, width, 16, false);
        Assert.Contains("Латник", frame.Text);
        Assert.Contains("Фляга → Защита", frame.Text);
        Assert.Contains("Жизнь 34", frame.Text);
        Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
    }

    [Fact]
    public void ComparingDepthsShowsTheLoadoutBeforeEachFightAndPreservesTheSave()
    {
        var played = new Expedition(CharacterClassEnum.Warrior, 0, Strategy.Tactical).Play();
        var run = played.Restart();
        foreach (var action in played.History)
        {
            Assert.True(run.Play(action));
            if (run.Cleared == 2) break;
        }
        Store.Write(run);
        string original = File.ReadAllText(Store.FilePath);
        var frames = Play("1", "8", "2", "d", "w", "d", "d", "s", "d", "", "a", "q");
        var first = new BattleReview(run, 1).Hero;
        var second = new BattleReview(run, 2).Hero;
        Assert.NotEqual(first.Level, second.Level);
        Assert.Contains(Labels.Identity(second), frames[4]);
        Assert.Contains(Labels.Identity(first), frames[5]);
        Assert.Contains($"Связи: {Labels.Links(first, first.Skills[0])}", frames[6]);
        Assert.Contains($"Изучено талантов: {first.Learned.Count}", frames[7]);
        Assert.Contains($"Изучено талантов: {second.Learned.Count}", frames[8]);
        var gear = second.Inventory.Equipped;
        Assert.Contains($"Снаряжение · {gear.Count}/10", frames[9]);
        var firstSlot = gear.Keys.Min();
        Assert.Contains(gear[firstSlot].Name, frames[9]);
        Assert.Contains(gear[firstSlot].Name, frames[11]);
        Assert.Equal(original, File.ReadAllText(Store.FilePath));
    }

    [Fact]
    public void TheSixteenthVictoryEndsTheCampaignUntilThePlayerEntersEcho()
    {
        var run = EchoCheckpoint.Before(16);
        var fight = EchoCheckpoint.Through(17).Skip(run.History.Count)
            .TakeWhile(d => d is Decision.Enter or Decision.Act).ToArray();
        foreach (var action in fight[..^1]) Assert.True(run.Play(action));
        Store.Write(run);

        var last = Assert.IsType<Decision.Act>(fight[^1]);
        var view = new BattleView(run.Hero, run.Battle!, run.Seed, 0);
        int key = Array.IndexOf(view.Commands, last.Command) + 1;
        Assert.True(key > 0);
        var frames = Play("1", key.ToString(), "1", "q");
        Assert.Contains("Этаж 16 пройден", frames[^2]);
        Assert.Contains("Кампания пройдена. Эхо — по желанию.", frames[^2]);
        Assert.DoesNotContain("Открыт этаж", frames[^2]);
        Assert.Contains("Пройдено: 16 из 16", frames[^1]);
        Assert.Contains("Этажи 17–24", frames[^1]);
        Assert.Equal(CampaignState.Crowned, Store.Read()!.State);

        var echo = Play("1", "1", "q");
        Assert.Contains("Этаж 16/16", echo[0]);
        Assert.Contains("Пройдено: 16 из 24", echo[^1]);
        Assert.Contains("Этаж 17/24", echo[^1]);
        Assert.Contains("Два хранителя на этаже 20", echo[^1]);
        Assert.True(Store.Read()!.EnteredEcho);
    }

    [Fact]
    public void FinalPairCanBeDefeatedFromAResumedSaveThroughTheTerminal()
    {
        var expedition = new Expedition(CharacterClassEnum.Warrior, 100, Strategy.Tactical, Build.For(Ascendancy.Berserker));
        var completed = expedition.Play();
        Assert.Equal(CampaignState.Completed, completed.State);
        var run = completed.Restart();
        foreach (var action in completed.History)
        {
            Assert.True(run.Play(action));
            if (run.Battle?.Room.Depth == Dungeon.FinalDepth) break;
        }
        Store.Write(run);

        // Continue, inspect the second guardian and select it. Then play using only menu keys.
        var keys = new List<string> { "1", "7", "2" };
        var attacks = new List<SkillId> { SkillId.Basic };
        attacks.AddRange(run.Hero.Skills);
        int selected = 1;
        foreach (var action in completed.History.Skip(run.History.Count).Cast<Decision.Act>())
        {
            var command = action.Command;
            var enemies = run.Battle!.Enemies;
            if (!enemies[selected].Alive) selected = 1 - selected;
            if (command.Kind == ActionKind.Attack && selected != command.Target)
            {
                keys.Add("d");
                selected = command.Target;
            }
            int key = command.Kind switch
            {
                ActionKind.Guard => 5,
                ActionKind.Flask => 6,
                _ => attacks.IndexOf(command.Skill) + 1
            };
            keys.Add(key.ToString());
            Assert.True(run.Play(action));
        }
        var frames = Play([.. keys, "1", "q"]);
        Assert.Contains("Противники", frames[2]);
        Assert.Contains(frames, frame => frame.Contains("Наследие"));
        Assert.Contains("Победа · Этаж 24 пройден", frames[^2]);
        Assert.Contains("Эхо пройдено", frames[^2]);
        Assert.DoesNotContain("Открыт этаж", frames[^2]);
        Assert.Contains("Тишина под городом", frames[^1]);
        Assert.Contains("Пройдено: 24 из 24", frames[^1]);
        var restored = Store.Read()!;
        Assert.Equal(CampaignState.Completed, restored.State);
        Assert.Equal(completed.History, restored.History);
    }

    [Fact]
    public void RejectsControlCharactersAndInvalidNamesBeforeCreatingTheFirstCheckpoint()
    {
        var frames = Play("1", "3", "\u001b[0m", "     ", "q");
        Assert.Contains("недопустимые", frames[3]);
        var run = Store.Read()!;
        Assert.Equal("Маг", run.Hero.Name);
        Assert.Empty(run.History);
    }

    [Fact]
    public void NameEditingInsertsAndDeletesAtTheCursor()
    {
        var terminal = new NameInput(new(Key.Text, Text: "хБрик!"), new(Key.First), new(Key.Left),
            new(Key.Erase), new(Key.Delete), new(Key.Right), new(Key.Text, Text: "и"), new(Key.Last),
            new(Key.Delete), new(Key.Erase), new(Key.Left), new(Key.Left), new(Key.Delete),
            new(Key.Text, Text: "ю"), new(Key.Pick));
        Assert.Equal("Бирюк", new Menu(terminal).Name("Воин"));
    }

    private sealed class NameInput(params Input[] keys) : ITerminal
    {
        private readonly Queue<Input> _keys = new(keys);

        public Input Read(Page page, int selected, int scroll, bool editing)
        {
            Assert.True(editing);
            return _keys.Dequeue();
        }
    }

    [Fact]
    public void DecliningReplacementProtectsEvenABrokenSave()
    {
        const string broken = "{";
        File.WriteAllText(Store.FilePath, broken);
        var frames = Play("1", "1", "1", "q");
        Assert.Contains("Не удалось открыть", frames[0]);
        Assert.Contains("перезапишет", frames[2]);
        Assert.Equal(broken, File.ReadAllText(Store.FilePath));
    }

    [Fact]
    public void FailedCheckpointIsVisibleInGameAndOnExit()
    {
        var terminal = new ScriptedTerminal("1", "1", "Грач", "q");
        var menu = new Menu(terminal);
        File.WriteAllText(Store.FilePath, "Файл вместо каталога");
        var invalid = new SaveStore(Path.Combine(Store.FilePath, "run.json"));
        Assert.Equal(1, new Game(menu, invalid, 19).Run());
        Assert.Contains("Не сохранено", terminal.Frames[^1]);
        Assert.StartsWith("Не сохранено", menu.Warning);
        Assert.Equal("Файл вместо каталога", File.ReadAllText(Store.FilePath));
    }

    [Fact]
    public void ScrollStopsAtTheLastVisibleLineAndReversesOnTheNextKey()
    {
        var panel = new Panel();
        for (int i = 0; i < 24; i++) panel.Add($"Строка {i:00}");
        var page = new Page("Свиток", [new("Назад")], _ => panel);
        var terminal = new ScriptedTerminal("]", "]", "]", "]", "[", "");
        Assert.Equal(0, new Menu(terminal).Choose(page));
        Assert.Contains("Строка 23", terminal.Frames[^2]);
        Assert.DoesNotContain("Строка 22", terminal.Frames[^1]);
        Assert.Contains("Строка 01", terminal.Frames[^1]);
    }

    [Fact]
    public void BagForgeAndTalentNavigationOnlyRecordCommittedChoices()
    {
        var frames = Play("1", "2", "Грач", "3", "4", "6", "0", "0", "4", "1", "2", "1", "0", "1", "q");
        Assert.Contains(frames, frame => frame.Contains("Путь за 4 очк."));
        Assert.Contains(frames, frame => frame.Contains("Примерка"));
        Assert.Contains(frames, frame => frame.Contains("Добавить свойство"));
        var run = Store.Read()!;
        Assert.Equal(1, run.Crafts);
        Assert.Collection(run.History, d => Assert.IsType<Decision.Forge>(d), d => Assert.IsType<Decision.Equip>(d));
    }

    [Fact]
    public void ClassAndCampArrowsPreviewChoicesBeforeEnteringTheSelectedRoom()
    {
        var frames = Play("1", "в", "", "Ирга", "ф", "в", "в", "у", "q");
        Assert.Contains("Яды и добивание", frames[2]);
        Assert.Contains("Алтарь охоты", frames[5]);
        Assert.Contains("Тихий ход", frames[6]);
        Assert.Contains("Сокровищница", frames[7]);
        Assert.Contains("ПРОГНОЗ", frames[8]);
        var run = Store.Read()!;
        Assert.Equal(CharacterClassEnum.Shadow, run.Hero.Class);
        Assert.Equal(new Decision.Enter(Route.Treasury), Assert.Single(run.History));
    }

    [Fact]
    public void QuickForgeReturnsToTheBagAndQuickEquipUsesTheDisplayedSlot()
    {
        var frames = Play("1", "1", "Грач", "4", "а", "1", "0", "у", "q");
        Assert.Contains("E надеть", frames[4]);
        Assert.Contains("Добавить свойство", frames[5]);
        Assert.Contains("Примерка", frames[7]);
        var run = Store.Read()!;
        Assert.Collection(run.History,
            d => Assert.Equal(new Decision.Forge(0), d),
            d => Assert.Equal(new Decision.Equip(0, Slot.Gloves), d));
        Assert.Empty(run.Hero.Inventory.Bag);
    }

    [Theory]
    [InlineData("r", "к", false)]
    [InlineData("x", "ч", true)]
    public void QuickTradeRequiresExplicitConfirmationInBothKeyboardLayouts(string key, string russian, bool salvage)
    {
        var frames = Play("1", "1", "Грач", "4", key, "", russian, "2", "q");
        Assert.Contains("Отмена", frames[5]);
        Assert.Contains("Примерка", frames[6]);
        Assert.Equal(frames[5], frames[7]);
        var run = Store.Read()!;
        Assert.Equal(new Decision.Trade(0, salvage), Assert.Single(run.History));
        Assert.Empty(run.Hero.Inventory.Bag);
    }

    [Fact]
    public void ABranchSwitchKeepsTheHoveredNodeAndSpendsOnlyOnConfirm()
    {
        var branch = Talents.Branches[1];
        var frames = Play("1", "1", "Грач", "3", "1", "s", "d", "1", "q");
        Assert.Contains($"◆ {branch.Name}", frames[7]);
        Assert.Contains("← Основы · 2/6 →", frames[7]);
        Assert.Contains($"→ {Talents.Describe(branch.Junction).Name}", frames[7]);
        Assert.Contains($"▸ 2 {branch.Name}", frames[^1]);
        Assert.Equal(new Decision.Learn(branch.Root), Assert.Single(Store.Read()!.History));
    }

    [Fact]
    public void ComparingASupportAcrossSkillsOnlyMovesItWhenConfirmed()
    {
        var frames = Play("1", "1", "Грач", "2", "1", "d", "ф", "в", "", "0", "q");
        Assert.Contains("После снятия", frames[5]);
        Assert.Contains("Снимется с умения «Стальной удар»", frames[6]);
        Assert.Contains("Сила 22  −3 м.  →  Сила 17  −1 м.", frames[6]);
        Assert.Equal(frames[5], frames[7]);
        Assert.Equal(frames[6], frames[8]);
        Assert.Contains("После снятия", frames[9]);
        Assert.Contains("▸ 2 Разлом", frames[10]);
        var run = Store.Read()!;
        Assert.Equal(new Decision.Link(Support.Thrift, SkillId.Sunder), Assert.Single(run.History));
        Assert.Equal(SkillId.Sunder, run.Hero.Links[Support.Thrift]);
    }

    [Fact]
    public void SupportsToggleInPlaceAndReplaceWorksEvenWhileHoveringABlockedSupport()
    {
        var frames = Play("1", "1", "Грач", "6", "7", "2", "2", "0", "0", "2", "1", "", "1", "s", "к", "2", "q");
        Assert.Contains("После снятия", frames[11]);
        Assert.Contains("Нет поддержек", frames[12]);
        Assert.Contains("Сначала снимите поддержку", frames[14]);
        Assert.Contains("Выберите умение", frames[15]);
        var run = Store.Read()!;
        Assert.Collection(run.History,
            d => Assert.Equal(new Decision.BuySkill(SkillId.DoubleStrike), d),
            d => Assert.Equal(new Decision.Unlink(Support.Thrift), d),
            d => Assert.Equal(new Decision.Link(Support.Fan, SkillId.SteelStrike), d),
            d => Assert.Equal(new Decision.SetSkill(0, SkillId.DoubleStrike), d));
        Assert.Empty(run.Hero.Links);
    }

    [Fact]
    public void TransferringFromAnEarlierBagSlotKeepsTheCorrectItemSelectedAndReplaysTheResult()
    {
        var run = Campaign.Start("Пепел", CharacterClassEnum.Warrior, 37);
        Assert.True(run.Play(new Decision.Trade(0, true)));
        Assert.True(run.Play(new Decision.Buy(0)));
        Assert.True(run.Play(new Decision.Unequip(Slot.Weapon1)));
        Store.Write(run);
        var property = run.Hero.Inventory.Bag[0].Affixes[0];
        var preview = Play("1", "4", "2", "2", "2", "1", "1", "1", "q");
        Assert.Contains(preview, f => f.Contains("Перенос · результат") && f.Contains("Примерка"));
        Assert.Equal(run.History, Store.Read()!.History);
        var frames = Play("1", "4", "2", "2", "2", "1", "1", "2", "1", "q");
        Assert.Contains(frames, f => f.Contains("Закреплено навсегда"));
        var saved = Store.Read()!;
        Assert.Equal(run.Hero.Shards - TransferPlan.Cost, saved.Hero.Shards);
        Assert.Empty(saved.Hero.Inventory.Bag);
        Assert.Equal(property with { Bound = true }, Assert.Single(saved.Hero.Inventory.Equipped[Slot.Weapon1].Affixes));
    }

    [Fact]
    public void KeeperGiftsUnlockInOrderAndReplayBeforeTheNextFight()
    {
        var played = new Expedition(CharacterClassEnum.Warrior, 0, Strategy.Tactical).Play();
        var run = played.Restart();
        foreach (var decision in played.History)
        {
            Assert.True(run.Play(decision));
            if (run.Cleared == Dungeon.BossInterval) break;
        }
        Assert.False(run.Play(new Decision.Infuse(Infusion.Mirror)));
        Store.Write(run);
        var frames = Play("1", "9", "4", "3", "0", "1", "1", "q");
        Assert.Contains(frames, f => f.Contains("Победите хранителя на этаже 8"));
        Assert.Contains(frames, f => f.Contains("Ржавчина Ключника") && f.Contains("Лечение 25%"));
        var restored = Store.Read()!;
        Assert.Equal(Infusion.Rust, restored.Hero.Infusion);
        Assert.False(restored.Play(new Decision.Infuse(Infusion.None)));
        Assert.True(restored.Play(new Decision.Act(Command.Flask)));
        Assert.All(restored.Battle!.Enemies, e => Assert.True(e.Effects.Has(Status.Fracture)));
        Store.Write(restored);
        var loaded = Store.Read()!;
        Assert.Equal(restored.LastTurn!.Events, loaded.LastTurn!.Events);
        Assert.Equal(restored.History, loaded.History);
    }

    [Fact]
    public void DisabledActionsStayInTheMenuAndRussianKeysNavigate()
    {
        var terminal = new ScriptedTerminal("2", "99", "ы", "х", "ъ", "ц", "в", "ф", "ы", "");
        var menu = new Menu(terminal);
        var page = new Page("Тест", [new("Один"), new("Два", Blocked: "Закрыто"), new("Три")],
            i => new Panel { $"Выбор {i + 1}" });
        var adjustments = new List<int>();
        Assert.Equal(2, menu.Choose(() => page, 0, (_, delta) => adjustments.Add(delta)));
        Assert.Contains("Закрыто", terminal.Frames[1]);
        Assert.Equal([1, -1], adjustments);
        Assert.False(menu.Exiting);
        Assert.Equal(0, terminal.Remaining);
    }
}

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
    public void PostmortemReviewCannotChangeTheSavedOutcome()
    {
        var dead = new Expedition(CharacterClassEnum.Shadow, 7, Strategy.Basic).Play();
        Assert.Equal(CampaignState.Fallen, dead.State);
        Store.Write(dead);
        var original = File.ReadAllText(Store.FilePath);
        var frames = Play("1", "2", "", "", "1", "0", "0", "0", "0", "q");
        Assert.Contains("Разбор боёв", frames[2]);
        Assert.Contains("Сравнение", frames[5]);
        Assert.Contains("Герой пал", frames[^1]);
        Assert.Equal(original, File.ReadAllText(Store.FilePath));
    }

    [Fact]
    public void ComparingDepthsShowsTheLoadoutBeforeEachFightAndPreservesTheSave()
    {
        var played = new Expedition(CharacterClassEnum.Warrior, 0, Strategy.Tactical).Play();
        var run = Campaign.Start(played.Hero.Name, played.Hero.Class, played.Seed);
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
    public void FinalPairCanBeDefeatedFromAResumedSaveThroughTheTerminal()
    {
        var expedition = new Expedition(CharacterClassEnum.Warrior, 100, Strategy.Tactical, Build.For(Ascendancy.Berserker));
        var completed = expedition.Play();
        Assert.Equal(CampaignState.Completed, completed.State);
        var run = Campaign.Start(completed.Hero.Name, completed.Hero.Class, completed.Seed);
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
        Assert.Contains("Победа", frames[^2]);
        Assert.Contains("Тишина под городом", frames[^1]);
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
        Assert.Contains($"‹{branch.Name}›", frames[7]);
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
        Assert.Contains("Сила 22  −3 ф.  →  Сила 17  −1 ф.", frames[6]);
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
        var frames = Play("1", "1", "Грач", "2", "1", "", "1", "s", "к", "2", "q");
        Assert.Contains("После снятия", frames[5]);
        Assert.Contains("Нет поддержек", frames[6]);
        Assert.Contains("Сначала снимите поддержку", frames[8]);
        Assert.Contains("Выберите умение", frames[9]);
        var run = Store.Read()!;
        Assert.Collection(run.History,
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
        var run = Campaign.Start(played.Hero.Name, played.Hero.Class, played.Seed);
        foreach (var decision in played.History)
        {
            Assert.True(run.Play(decision));
            if (run.Cleared == Dungeon.BossInterval) break;
        }
        Assert.False(run.Play(new Decision.Infuse(Infusion.Mirror)));
        Store.Write(run);
        var frames = Play("1", "9", "4", "3", "0", "1", "1", "q");
        Assert.Contains(frames, f => f.Contains("Победите хранителя на глубине 8"));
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

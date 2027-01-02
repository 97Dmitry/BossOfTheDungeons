using System.Text.Json.Nodes;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class WorkshopTalentTests
{
    internal static string Example => Path.Combine(Path.GetDirectoryName(ModFileTests.Example)!, "apprentice.json");

    [Fact]
    public void OpeningAnEarlierTurnStillRejectsALaterDoorTheHeroCannotPayFor()
    {
        var pack = ModFile.Read(Example);
        var run = new WorkshopRun(pack, 37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("oil"));
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("teeth"));

        var journal = run.Journal;
        Assert.Equal(1, journal.Restore(pack, 2).Hero.Points);
        var steps = journal.Steps;
        var edited = journal with { Steps = steps.SetItem(3, steps[3] with { ExitId = "quilt" }) };
        var error = Assert.Throws<InvalidDataException>(() => edited.Restore(pack, 2));
        Assert.Contains("№4", error.Message);
    }

    [Fact]
    public void TemperingTheBladeLeavesOnePointAndClosesTheTwoPointLiningUntilRestart()
    {
        var pack = ModFile.Read(Example);
        var run = new WorkshopRun(pack, 37);
        Assert.Equal(3, run.Hero.Points);
        Assert.False(run.Take("oil"));
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        var fork = run.Journal;
        Assert.True(run.Take("oil"));
        Assert.True(run.Hero.Has(Talent.Temper));
        Assert.False(run.Hero.Has(Talent.Plates));
        Assert.Equal(1, run.Hero.Points);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        int money = run.Hero.Gold;
        Assert.False(run.Take("quilt"));
        Assert.Equal(money, run.Hero.Gold);
        Assert.Equal(3, run.Journal.Steps.Length);
        Assert.True(run.Take("teeth"));
        Assert.True(run.Hero.Has(Talent.SawEdge));
        Assert.Equal(0, run.Hero.Points);
        var again = run.Journal.Restore(ModFile.Read(Example));
        Assert.Equal(run.Hero.Learned, again.Hero.Learned);
        Assert.Equal(run.Hero.Points, again.Hero.Points);

        var armour = fork.Restore(pack);
        Assert.True(armour.Take("rivet"));
        Assert.Equal(2, armour.Hero.Points);
        Assert.True(armour.Play(Command.Attack(SkillId.Basic)));
        Assert.True(armour.Take("quilt"));
        Assert.True(armour.Hero.Has(Talent.Plates));
        Assert.True(armour.Hero.Has(Talent.Vigor));
        Assert.Equal(0, armour.Hero.Points);
        Assert.Equal(run.Hero.Stats().Life + 20, armour.Hero.Stats().Life);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(armour.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Battle.Enemies[0].Health < armour.Battle.Enemies[0].Health);
    }

    [Fact]
    public void TheCatalogExposesEachCombatEffectOnceAndKeepsItsBuiltInRestrictions()
    {
        Assert.Equal(Enum.GetValues<Talent>(), WorkshopCatalog.Effects.Values.Order());
        Assert.All(WorkshopCatalog.Effects.Keys, id => Assert.Matches("^[a-z][a-z0-9-]{0,31}$", id));
        var source = ModFile.Open(Example, 37).Editor!.Source;
        var nodes = source.Tree.Nodes;
        nodes[0] = nodes[0] with { Effect = "meteor", Excludes = null };
        nodes[1] = nodes[1] with { Effect = "shatter", Excludes = null };
        nodes[2] = nodes[2] with { Effect = "lint" };
        var pack = ModFile.Compile(source);
        var first = pack.Start.Exits[0].Talent!;
        var second = pack.Start.Exits[1].Talent!;
        Assert.Equal(first.Slot, Assert.Single(second.Excludes).Slot);
        Assert.Equal(second.Slot, Assert.Single(first.Excludes).Slot);
        var run = new WorkshopRun(pack, 37);
        int life = run.Hero.Stats().Life;
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("oil"));
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("teeth"));
        Assert.Equal(life + 14, run.Hero.Stats().Life);
        Assert.True(run.Hero.Has(Talent.Lint));
    }

    [Fact]
    public void ALoopWithAnEntranceCanBePlayedWhenTheEarlierDoorOpensEitherBranch()
    {
        var source = ModFile.Open(Example, 37).Editor!.Source;
        var nodes = source.Tree.Nodes;
        nodes[2] = nodes[2] with { Parents = ["quench", "lining"] };
        nodes[3] = nodes[3] with { Parents = ["patch", "file"] };
        var run = new WorkshopRun(ModFile.Compile(source), 37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("rivet"));
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.False(run.Take("teeth"));
        Assert.True(run.Take("quilt"));
    }

    [Theory]
    [InlineData("repeat", "Повтор")]
    [InlineData("repeat-group", "Повтор")]
    [InlineData("unknown", "эффект")]
    [InlineData("number", "эффект")]
    [InlineData("effect", "уже выбран")]
    [InlineData("parent", "absent")]
    [InlineData("cycle", "цикл")]
    [InlineData("self", "вход")]
    [InlineData("parent-twice", "вход")]
    [InlineData("conflict", "Исключение")]
    [InlineData("requires-forbidden", "исключать")]
    [InlineData("group", "группа")]
    [InlineData("empty-group", "пуста")]
    [InlineData("missing-exit", "талант")]
    [InlineData("unused", "недостижим")]
    [InlineData("over-budget", "Цена")]
    [InlineData("too-many-points", "запас")]
    [InlineData("unaffordable", "Все выходы закрыты")]
    public void TheCompilerChecksTheWholeMapBeforeTheFirstFight(string fault, string reason)
    {
        var doc = JsonNode.Parse(File.ReadAllText(Example))!;
        var tree = doc["tree"]!;
        var groups = tree["groups"]!.AsArray();
        var nodes = tree["nodes"]!.AsArray();
        var start = nodes[0]!;
        var fork = doc["halls"]![0]!["exits"]!;
        switch (fault)
        {
            case "repeat": nodes.Add(start.DeepClone()); break;
            case "repeat-group": groups.Add(groups[0]!.DeepClone()); break;
            case "unknown": start["effect"] = "run-script"; break;
            case "number": start["effect"] = "1"; break;
            case "effect": start["effect"] = "plates"; break;
            case "parent": start["parents"] = new JsonArray("absent"); break;
            case "cycle":
                nodes[2]!["parents"] = new JsonArray("lining");
                nodes[3]!["parents"] = new JsonArray("file");
                break;
            case "self": start["parents"] = new JsonArray("quench"); break;
            case "parent-twice": nodes[2]!["parents"] = new JsonArray("quench", "quench"); break;
            case "conflict": start["excludes"] = null; break;
            case "requires-forbidden": start["parents"] = new JsonArray("patch"); break;
            case "group": start["group"] = "other"; break;
            case "empty-group": nodes[0]!["group"] = "mail"; nodes[2]!["group"] = "mail"; break;
            case "missing-exit": fork[1]!["talent"] = "missing"; break;
            case "unused": doc["halls"]![1]!["exits"]![1]!["talent"] = null; break;
            case "over-budget": start["cost"] = 4; break;
            case "too-many-points": tree["budget"] = 21; break;
            case "unaffordable": nodes[2]!["cost"] = 2; break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }
        var error = Assert.Throws<InvalidDataException>(() => ModFile.Parse(
            System.Text.Encoding.UTF8.GetBytes(doc.ToJsonString()), "test"));
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void ChangingOnlyThePriceInvalidatesBothTheJournalAndTheGuestsClaim()
    {
        var session = ModFile.Open(Example, 37);
        session.Start();
        var run = session.Run!;
        var source = session.Editor!.Source;
        source.Tree.Nodes[0] = source.Tree.Nodes[0] with { Cost = 1 };
        var edited = ModFile.Compile(source);
        Assert.NotEqual(ModStamp.From(run.Pack), ModStamp.From(edited));
        Assert.Contains("Контрольная сумма", Assert.Throws<InvalidDataException>(() => run.Journal.Restore(edited)).Message);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("oil"));
        Assert.Equal(1, run.Hero.Points);
    }

    [Fact]
    public void RenamingATalentUpdatesExclusionsDoorsAndAlternativesInOneUndoStep()
    {
        var session = ModFile.Open(Example, 37);
        var editor = session.Editor!;
        var original = editor.Source;
        Assert.Null(editor.SetTalent(0, original.Tree.Nodes[0] with { Id = "hammer" }));
        Assert.Equal("hammer", editor.Source.Tree.Nodes[1].Excludes);
        Assert.Equal("hammer", editor.Source.Halls[0].Exits[0].Talent);
        Assert.Equal(["hammer", "patch"], editor.Source.Tree.Nodes[2].Parents);
        Assert.Null(editor.Error);
        Assert.Null(editor.Undo());
        Assert.Same(original, editor.Source);
        Assert.Null(editor.Redo());
        Assert.Null(editor.SetGroup(0, original.Tree.Groups[0] with { Id = "tools" }));
        Assert.Equal("tools", editor.Source.Tree.Nodes[0].Group);
        Assert.Equal("tools", editor.Source.Tree.Nodes[2].Group);
        Assert.NotNull(editor.RemoveGroup(0));
        Assert.Null(editor.RemoveTalent(0));
        Assert.Null(editor.Source.Halls[0].Exits[0].Talent);
        Assert.Null(editor.Source.Tree.Nodes[0].Excludes);
        Assert.Equal(["patch"], editor.Source.Tree.Nodes[1].Parents);
        Assert.Null(editor.Undo());
        Assert.Null(editor.SetBudget(2));
        Assert.NotNull(editor.Error);
        Assert.NotNull(session.TryStart());
        Assert.NotNull(session.SaveCopy());
        Assert.Null(editor.Undo());
        Assert.Null(session.TryStart());
    }
}

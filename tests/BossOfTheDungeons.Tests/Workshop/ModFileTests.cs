using System.Text;
using System.Text.Json.Nodes;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class ModFileTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-workshop-");
    private string PathToMod => Path.Combine(_folder.FullName, "author.json");
    public void Dispose() => _folder.Delete(true);

    private static JsonObject Source() => JsonNode.Parse(File.ReadAllText(Example))!.AsObject();
    private HallPack Read(string json)
    {
        File.WriteAllText(PathToMod, json);
        return ModFile.Read(PathToMod);
    }

    [Fact]
    public void ExampleIsACompleteForkWithTwoDifferentRewards()
    {
        var pack = ModFile.Read(Example);
        var hall = Assert.Single(pack.Halls);
        Assert.Same(hall, pack.Start);
        Assert.Equal(3, pack.Schema);
        Assert.Equal("fork", hall.Id);
        Assert.Equal("Часовой", hall.EncounterInfo.Name);
        Assert.Equal(EnemyKind.Guard, Assert.Single(hall.Enemies).Kind);
        Assert.Equal(2, hall.Exits.Length);
        Assert.All(hall.Exits, exit => Assert.Null(exit.Target));
        Assert.Equal(["Кошель сборщика", "Осколки породы"], hall.Exits.Select(e => e.RewardInfo.Name));
        Assert.NotEqual(hall.Exits[0].Reward.Gold, hall.Exits[1].Reward.Gold);
    }

    [Theory]
    [InlineData("encounters", "name", "Караул")]
    [InlineData("encounters", "description", "Слышен скрип ворот.")]
    [InlineData("encounters", "symbol", "#")]
    [InlineData("rewards", "name", "Плата за проезд")]
    [InlineData("rewards", "description", "В кошеле звенит мелочь.")]
    [InlineData("rewards", "symbol", "+")]
    public void EveryLabelFieldIsRequiredAndChangingItInvalidatesTheRecording(string section, string field, string text)
    {
        var source = Source();
        var item = source[section]![0]!.AsObject();
        var run = new WorkshopRun(ModFile.Read(Example), 37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(item.Remove(field));
        Assert.Throws<InvalidDataException>(() => Read(source.ToJsonString()));

        item[field] = text;
        var edited = Read(source.ToJsonString());
        Assert.NotEqual(run.Pack.Checksum, edited.Checksum);
        Assert.Contains("Контрольная сумма", Assert.Throws<InvalidDataException>(() => run.Journal.Restore(edited)).Message);
    }

    [Theory]
    [InlineData("encounters", "name", "sentry", "36")]
    [InlineData("encounters", "description", "sentry", "120")]
    [InlineData("encounters", "symbol", "sentry", "ASCII")]
    [InlineData("rewards", "name", "purse", "36")]
    [InlineData("rewards", "description", "purse", "120")]
    [InlineData("rewards", "symbol", "purse", "ASCII")]
    public void InvalidLabelsIdentifyTheEncounterOrReward(string section, string field, string id, string reason)
    {
        var source = Source();
        var item = source[section]![0]!;
        item[field] = field switch
        {
            "name" => new string('Я', 37),
            "description" => new string('Я', 121),
            _ => "М"
        };
        var error = Assert.Throws<InvalidDataException>(() => Read(source.ToJsonString()));
        Assert.Contains(id, error.Message);
        Assert.Contains(reason, error.Message);
    }

    [Theory]
    [InlineData("schema", "схем")]
    [InlineData("entry", "absent")]
    [InlineData("target", "mint")]
    [InlineData("reward", "absent")]
    [InlineData("loop", "Цикл")]
    [InlineData("isolated", "недостижим")]
    [InlineData("duplicate-hall", "Повтор")]
    [InlineData("duplicate-reward", "Повтор")]
    [InlineData("duplicate-encounter", "Повтор")]
    [InlineData("duplicate-door", "Повтор")]
    [InlineData("missing-enemies", "противник")]
    [InlineData("unknown-enemy", "dragon")]
    [InlineData("region", "outside")]
    [InlineData("condition", "unknown")]
    [InlineData("repeat-condition", "повтор")]
    [InlineData("empty-reward", "пуст")]
    [InlineData("large-reward", "предел")]
    [InlineData("life", "жизнь")]
    [InlineData("title", "36")]
    [InlineData("blank", "120")]
    [InlineData("symbol", "ASCII")]
    [InlineData("identifier", "идентификатор")]
    [InlineData("empty", "от 1")]
    [InlineData("null-door", "Пустой")]
    [InlineData("null-condition", "идентификатор")]
    [InlineData("null-foe", "жизнь")]
    [InlineData("missing-field", "JSON")]
    [InlineData("script", "JSON")]
    [InlineData("format", "управляющих")]
    public void InvalidWorkshopPacksReportTheCauseWithoutPrintingControlCharacters(string scenario, string detail)
    {
        var source = Source();
        var halls = source["halls"]!.AsArray();
        var hall = halls[0]!;
        var doors = hall["exits"]!.AsArray();
        var exit = doors[0]!;
        var encounters = source["encounters"]!.AsArray();
        var enemies = encounters[0]!["enemies"]!.AsArray();
        var rewards = source["rewards"]!.AsArray();
        switch (scenario)
        {
            case "schema": source["schema"] = 999; break;
            case "entry": source["start"] = "absent"; break;
            case "target": exit["target"] = "absent"; break;
            case "reward": exit["reward"] = "absent"; break;
            case "loop": exit["target"] = "fork"; break;
            case "isolated": halls.Add(hall.DeepClone()); halls[1]!["id"] = "hidden"; break;
            case "duplicate-hall": halls.Add(hall.DeepClone()); break;
            case "duplicate-reward": rewards.Add(rewards[0]!.DeepClone()); break;
            case "duplicate-encounter": encounters.Add(encounters[0]!.DeepClone()); break;
            case "duplicate-door": doors.Add(exit.DeepClone()); break;
            case "missing-enemies": enemies.Clear(); break;
            case "unknown-enemy": enemies[0]!["kind"] = "dragon"; break;
            case "region": hall["region"] = "outside"; break;
            case "condition": hall["hazards"]![0] = "unknown"; break;
            case "repeat-condition": hall["hazards"]!.AsArray().Add("silence"); break;
            case "empty-reward": rewards[0]!["gold"] = 0; rewards[0]!["experience"] = 0; break;
            case "large-reward": rewards[0]!["shards"] = int.MaxValue; break;
            case "life": enemies[0]!["life"] = 0; break;
            case "title": hall["name"] = new string('я', 37); break;
            case "blank": exit["description"] = " "; break;
            case "symbol": hall["symbol"] = "AB"; break;
            case "identifier": exit["id"] = "../target"; break;
            case "empty": doors.Clear(); break;
            case "null-door": doors[0] = null; break;
            case "null-condition": hall["hazards"]![0] = null; break;
            case "null-foe": enemies[0] = null; break;
            case "missing-field": exit.AsObject().Remove("target"); break;
            case "script": hall["script"] = "extra"; break;
            case "format": source["name"] = "зал\u202e"; break;
            default: throw new ArgumentOutOfRangeException(nameof(scenario));
        }
        var error = Assert.Throws<InvalidDataException>(() => Read(source.ToJsonString()));
        Assert.Contains(detail, error.Message);
        Assert.DoesNotContain('\u202e', error.Message);
    }

    [Fact]
    public void RejoiningPathsAreLegalButASingleBackEdgeWithAnAlternativeExitIsNot()
    {
        var doc = Source();
        var halls = doc["halls"]!.AsArray();
        var hall = halls[0]!;
        halls.Add(hall.DeepClone());
        halls[1]!["id"] = "second";
        foreach (var door in hall["exits"]!.AsArray()) door!["target"] = "second";
        Assert.Equal(2, Read(doc.ToJsonString()).Halls.Length);
        halls[1]!["exits"]![0]!["target"] = "fork";
        var error = Assert.Throws<InvalidDataException>(() => Read(doc.ToJsonString()));
        Assert.Contains("second", error.Message);
        Assert.Contains("mint", error.Message);
        Assert.Contains("Цикл", error.Message);
    }

    [Fact]
    public void BoundsAreCheckedEvenForAValidPrefixAndLargeGraphs()
    {
        var json = File.ReadAllText(Example);
        int remaining = WorkshopCatalog.MaxBytes - Encoding.UTF8.GetByteCount(json);
        var padded = json + new string(' ', remaining);
        Assert.Equal("two-doors", Read(padded).Id);
        Assert.Throws<InvalidDataException>(() => Read(padded + " "));
        Assert.Throws<InvalidDataException>(() => Read("{\"schema\":3," + json[1..]));
        Assert.Throws<InvalidDataException>(() => Read("null"));
        Assert.Throws<InvalidDataException>(() => Read(new string('[', 50)));
        var doc = Source();
        var halls = doc["halls"]!.AsArray();
        for (int i = 1; i < WorkshopCatalog.MaxHalls; i++)
        {
            halls.Add(halls[i - 1]!.DeepClone());
            halls[i]!["id"] = $"hall-{i}";
            halls[i - 1]!["exits"]![0]!["target"] = $"hall-{i}";
        }
        Assert.Equal(WorkshopCatalog.MaxHalls, Read(doc.ToJsonString()).Halls.Length);
        var doors = halls[0]!["exits"]!.AsArray();
        doors.Add(doors[0]!.DeepClone());
        doors[2]!["id"] = "extra";
        Assert.Contains("переходов", Assert.Throws<InvalidDataException>(() => Read(doc.ToJsonString())).Message);
    }

    [Fact]
    public void TemplateIsPortableAndNeverOverwritesAnExistingFile()
    {
        ModFile.CreateExample(PathToMod);
        Assert.Throws<IOException>(() => ModFile.CreateExample(PathToMod));
        var pack = ModFile.Read(PathToMod);
        var doc = Source();
        doc.Remove("schema");
        doc.Add("schema", WorkshopCatalog.Schema);
        Assert.Equal(pack.Checksum, Read("\uFEFF\r\n" + doc.ToJsonString()).Checksum);
        Assert.Equal(64, pack.Checksum.Length);
        Assert.Equal(Enum.GetValues<EnemyKind>(), WorkshopCatalog.Enemies.Values.Order());
        Assert.Equal(Enum.GetValues<Hazard>(), WorkshopCatalog.Hazards.Values.Order());
    }

    [Fact]
    public void LiveRunIsPinnedAndChangedPrizeBlocksReplayBeforeTheFirstAction()
    {
        ModFile.CreateExample(PathToMod);
        var session = new WorkshopSession(() => ModFile.Read(PathToMod), 37);
        session.Start();
        var run = session.Run!;
        var doc = Source();
        doc["rewards"]![0]!["gold"] = 26;
        var next = Read(doc.ToJsonString());
        Assert.NotNull(session.Reload());
        Assert.Same(run.Pack, session.Pack);
        while (!run.Battle.Over) Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("mint"));
        Assert.Equal(25, run.LastReward!.Gold);
        session.Reset();
        var journal = session.Recording!;
        string log = Path.Combine(_folder.FullName, "trial.botd");
        WorkshopRecording.Write(log, journal);
        Assert.Throws<IOException>(() => WorkshopRecording.Write(log, journal));
        var replay = WorkshopRecording.Replay(log, session.Pack);
        Assert.Equal(run.Hero.Health, replay.Hero.Health);
        Assert.Equal(run.LastReward.Gold, replay.LastReward!.Gold);

        Assert.Null(session.Reload());
        Assert.Null(session.Recording);
        Assert.Equal(next.Checksum, session.Pack.Checksum);
        var mismatch = Assert.Throws<InvalidDataException>(() => WorkshopRecording.Replay(log, session.Pack));
        Assert.Contains(journal.Checksum, mismatch.Message);
    }

    [Theory]
    [InlineData("Skill", "Basic, Basic")]
    [InlineData("Kind", "Attack, Guard")]
    [InlineData("Kind", "attack")]
    [InlineData("ExitId", null)]
    [InlineData("Target", null)]
    public void RecordingRequiresOneExactNameAndAllStepFields(string field, string? value)
    {
        var pack = ModFile.Read(Example);
        var run = new WorkshopRun(pack, 37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        var doc = JsonNode.Parse(WorkshopRecording.Encode(run.Journal))!;
        var step = doc["Steps"]![0]!;
        var owner = (field == "ExitId" ? step : step["Command"]!).AsObject();
        if (value == null) Assert.True(owner.Remove(field));
        else owner[field] = value;
        var path = Path.Combine(_folder.FullName, "bad.botd");
        File.WriteAllText(path, doc.ToJsonString());
        Assert.Throws<InvalidDataException>(() => WorkshopRecording.Replay(path, pack));
    }

    internal static string Example
    {
        get
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "BossOfTheDungeons.sln")))
                root = root.Parent;
            return Path.Combine(root!.FullName, "examples", "two-doors.json");
        }
    }
}

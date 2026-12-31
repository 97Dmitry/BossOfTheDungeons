using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GuideLinkTests
{
    private static Discoveries Known => new([EnemyKind.Viper], [], [SkillId.Needles], [UniqueId.TwinFangs]);

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TerminalOpensTheKnownSourceAndItsRewardsAndReturnsToTheSameEntry(int width, int height)
    {
        var terminal = new ScriptedTerminal("3", "1", "0", "0", "4", "1", "0", "0", "1", "1", "0", "0", "q")
        { Width = width, Height = height };
        Encyclopedia.Show(new Menu(terminal), Known);
        Assert.Equal(0, terminal.Remaining);
        var frames = terminal.Frames;
        Assert.Contains("Кровяная гадюка", frames[2]);
        Assert.Contains("Кровяная гадюка", frames[6]);
        Assert.Contains("Три иглы", frames[10]);
        Assert.Contains("Парные клыки", frames[10]);
        Assert.Equal(frames[1], frames[3]);
        Assert.Equal(frames[5], frames[7]);
        Assert.Equal(frames[9], frames[11]);
        Assert.All(frames, frame =>
        {
            Assert.DoesNotContain("Садовница", frame);
            Assert.DoesNotContain("Вдова моста", frame);
            Assert.DoesNotContain("Ловчая сеть", frame);
            Assert.DoesNotContain("Ртутная реторта", frame);
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width));
        });
    }

    [Fact]
    public void NarrowLootListKeepsTheScrollHintWhenTheLastRuleDoesNotFit()
    {
        var known = new Discoveries([EnemyKind.Viper], [], [SkillId.Needles, SkillId.Web, SkillId.DistillVenom],
            [UniqueId.Barbs, UniqueId.ThinIce, UniqueId.Retort, UniqueId.TwinFangs]);
        var terminal = new ScriptedTerminal("1", "1", "w", "]", "]", "]", "q") { Width = 42, Height = 16 };
        Encyclopedia.Show(new Menu(terminal), known);
        Assert.Contains("Парные клыки", terminal.Frames[3]);
        Assert.Contains("[ ]", terminal.Frames[3]);
        Assert.Matches(@"с\s+5-го\s+этажа", terminal.Frames[^1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DesktopUsesTheSameKnownSourcesInCampAndArchiveWithoutChangingEitherFile(bool archive)
    {
        var store = new MemoryCampaignStore();
        store.Write(Campaign.Start("Искра", CharacterClassEnum.Mage, 37));
        store.WriteChronicle(RunBook.Empty with { Knowledge = Known });
        var book = store.Chronicle;
        var journal = store.Journal;
        using var session = CampaignSession.Open(store);
        var game = new Journey(session, 37);
        if (archive)
        {
            Open(game, "Хроника");
            Open(game, "Открытия");
        }
        else Open(game, "Энциклопедия");
        Open(game, "Враги");
        Open(game, "Кровяная гадюка");
        Assert.Equal(["Три иглы", "Парные клыки"], game.Choices.Select(row => row.Name));
        Assert.All(game.Choices, choice => Assert.DoesNotContain("Садовница", choice.Detail));
        game.Back();
        game.Back();
        foreach (var section in new[] { "Уникальные вещи", "Редкие приёмы" })
        {
            Open(game, section);
            Assert.DoesNotContain("Вдова моста", Assert.Single(game.Choices).Detail);
            game.Confirm();
            var source = Assert.Single(game.Choices);
            Assert.Equal("Кровяная гадюка", source.Name);
            Assert.Contains("сопротивление хаосу", source.Detail);
            game.Back();
            game.Back();
            Assert.Equal(section, game.Choices[game.Selected].Name);
        }
        Assert.Same(book, store.Chronicle);
        Assert.Same(journal, store.Journal);
    }

    [Fact]
    public void EnemyLinksMatchTheLootTablesAndHuntsInBothWorlds()
    {
        var kinds = Enum.GetValues<EnemyKind>();
        var items = Enum.GetValues<UniqueId>().Where(id => id != UniqueId.None);
        var known = new Discoveries([.. kinds], [], [.. Grimoire.All], [.. items]);
        var store = new MemoryCampaignStore();
        store.WriteChronicle(RunBook.Empty with { Knowledge = known });
        using var session = CampaignSession.Open(store);
        var game = new Journey(session, 37);
        game.Archive();
        Open(game, "Открытия");
        Open(game, "Враги");
        var hunters = Enumerable.Range(1, Dungeon.FinalDepth)
            .Select(depth => Hunt.At(new RunRandom(37), depth)).OfType<Hunt>();
        foreach (var kind in kinds)
        {
            var enemy = new Enemy { Kind = kind, Strength = 1, MaxHealth = 1, Defense = default };
            var pool = MonsterLoot.For(new Dungeon(8, Route.Boss, [], [enemy]), enemy);
            var drops = (pool?.Items ?? []).Concat(hunters.Where(h => h.Kind == kind).Select(h => h.Prize));
            var expected = Grimoire.Pages(kind).Select(id => Skill.Get(id).Name).Concat(drops.Select(i => i.Name));
            Open(game, enemy.Name);
            Assert.Equal(expected.Order(), game.Choices.Select(row => row.Name).Order());
            game.Back();
        }
    }

    [Fact]
    public void DetachedPartyReviewKnowsOnlyEncountersInTheJournal()
    {
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Rogue), new("Ива", CharacterClassEnum.Mage)], 37);
        Assert.True(party.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        Assert.True(party.Play(0, new PartyDecision.Confirm(0, party.Pending!.Number)));
        Assert.True(party.Play(1, new PartyDecision.Confirm(1, party.Pending!.Number)));
        Assert.NotEmpty(party.Encountered);
        var before = party.History.ToArray();
        var view = Journey.PartyReview(party);
        Open(view, "Энциклопедия");
        Open(view, "Враги");
        Assert.Equal(party.Encountered.Order().Select(id => Bestiary.Get(id).Name), view.Choices.Select(row => row.Name));
        view.Back();
        view.Back();
        Assert.Equal("Энциклопедия", view.Choices[view.Selected].Name);
        Assert.Equal(before, party.History);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnsavedHeroReadsDiscoveriesFromTheCurrentCampaignOnly(bool review)
    {
        var run = AtlasCheckpoint.Open();
        var history = run.History.ToArray();
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        if (review) game.Review(readOnly: true);
        Open(game, "Энциклопедия");
        Open(game, "Враги");
        Assert.Contains(game.Choices, row => row.Name == "Ключник в цепях");
        Assert.DoesNotContain(game.Choices, row => row.Name == "Садовница");
        game.Back();
        Open(game, "Редкие приёмы");
        Assert.NotEmpty(run.Hero.Trophies);
        Assert.Equal(run.Hero.Trophies.Select(id => Skill.Get(id).Name).Order(), game.Choices.Select(row => row.Name).Order());
        Assert.Equal(history, run.History);
    }

    private static void Open(Journey game, string label)
    {
        var index = game.Choices.ToList().FindIndex(c => c.Name == label);
        Assert.True(index >= 0, $"Нет раздела «{label}» на экране «{game.Title}».");
        game.Select(index);
        Assert.Null(game.Choices[index].Blocked);
        game.Confirm();
    }
}

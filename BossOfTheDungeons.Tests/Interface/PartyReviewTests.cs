using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyReviewTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void JumpToTheRescueAndInspectThePriceBeforeEitherVote(int width, int height)
    {
        var store = ExampleSave.Open("revival.v15.json");
        var run = store.ReadForReview()!.Party!;
        var terminal = new ScriptedTerminal("r", "", "0", "q") { Width = width, Height = height };
        PartyReview.Open(run, new Menu(terminal));
        Assert.Contains("Искра", terminal.Frames[1]);
        Assert.Contains("Искра жизни", terminal.Frames[2]);
        Assert.DoesNotContain("Подтвердить", terminal.Frames[2]);
        Assert.Equal(0, terminal.Remaining);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ThePublishedExampleShowsTheVoteOrdersAndOutcomeWithoutChangingTheRecording(int width, int height)
    {
        var store = ExampleSave.Open("party.v15.json");
        var before = File.ReadAllBytes(store.FilePath);
        var saved = store.ReadForReview()!;
        Assert.Null(saved.Solo);
        var run = Assert.IsType<PartyCampaign>(saved.Party);
        Assert.Equal(1, run.Cleared);
        var history = run.History.ToArray();
        var terminal = new ScriptedTerminal("f", "0", "", "0", "1", "0", "4", "0", "7", "0", "f", "0", "q")
        {
            Width = width,
            Height = height
        };
        PartyReview.Open(run, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Разбор отряда", terminal.Frames[0]);
        Assert.Contains("Ход · Герой 1", terminal.Frames[1]);
        Assert.Contains("Победа отряда", terminal.Frames[3]);
        Assert.Contains("Состав отряда", terminal.Frames[5]);
        Assert.Contains("Предложение №3", terminal.Frames[7]);
        Assert.DoesNotContain("Подтвердить", terminal.Frames[7]);
        Assert.Contains("Ход · Герой 2", terminal.Frames[9]);
        Assert.Contains("Прикрытие", terminal.Frames[11]);
        Assert.Contains("Цель · Герой 2", terminal.Frames[11]);
        Assert.Equal(history, run.History);
        Assert.Equal(before, File.ReadAllBytes(store.FilePath));
        Assert.False(File.Exists(store.ChroniclePath));
    }
}

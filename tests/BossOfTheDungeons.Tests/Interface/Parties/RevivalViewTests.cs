using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class RevivalViewTests
{
    [Theory]
    [InlineData(42, 16, Rescue.Spark)]
    [InlineData(42, 16, Rescue.Seal)]
    [InlineData(75, 24, Rescue.Spark)]
    [InlineData(76, 16, Rescue.Seal)]
    [InlineData(120, 36, Rescue.Seal)]
    public void ThePayerAndFallenOwnerSeeTheSameTermsBeforeChoosing(int width, int height, Rescue item)
    {
        var run = RevivalTests.Opportunity(item);
        var board = new PartyBoard();
        var offer = Assert.Single(board.Choices(run, 0), c => c.Id == "revive:2");
        var request = Assert.IsType<PartyDecision.Revive>(offer.Decision);
        Assert.Equal(new PartyDecision.Revive(0, 2, item), request);
        var preview = run.Preview(request)!;
        var terms = Assert.IsType<string[]>(board.Preview(run, 0, offer));
        Assert.Contains(terms, line => line.Contains($"{preview.Life}/{preview.After.Life}"));
        Assert.True(run.Play(0, request));
        int vote = run.Pending!.Number;
        Assert.False(run.Play(1, new PartyDecision.Confirm(1, vote)));
        Assert.False(run.Play(1, new PartyDecision.Decline(1, vote)));
        foreach (int seat in new[] { 0, 2 })
        {
            var view = PartyCampView.Build(run, seat);
            var frame = Layout.Render(view, 0, 0, width, height, color: false);
            Assert.Contains(Rescues.Name(item), frame.Text);
            Assert.Contains("Ива", frame.Text);
            Assert.Contains("Огонь", frame.Text);
            Assert.Contains($"{preview.Life}/{preview.After.Life}", frame.Text);
            var lines = view.Details(0).Select(line => line.Text).ToArray();
            Assert.Equal(terms, lines);
            var shared = board.Describe(run, seat);
            Assert.All(terms, term => Assert.Contains(term, shared));
            Assert.Contains(lines, line => line.Contains(item == Rescue.Seal ? "Штраф до конца похода" : "Штрафа нет"));
            if (item == Rescue.Seal)
                Assert.Contains(lines, line => line.Contains($"резерв {preview.Before.ReservedMana} → {preview.After.ReservedMana}"));
            Assert.DoesNotContain(view.Options, option => option.Label is "Подтвердить" or "Отказаться");
        }
        Assert.True(run.Play(2, new PartyDecision.Decline(2, vote)));
        Assert.False(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.Equal(1, run.Heroes[0].Count(item));
    }
}

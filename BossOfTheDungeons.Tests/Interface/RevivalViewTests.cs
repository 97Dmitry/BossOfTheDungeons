using BossOfTheDungeons.GUI;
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
        var menu = new PartyCampView(run, 0);
        int proposal = Enumerable.Range(0, menu.Page.Options.Count)
            .Single(i => menu.Reply(i) is PartyDecision.Revive { To: 2 });
        var request = Assert.IsType<PartyDecision.Revive>(menu.Reply(proposal));
        Assert.Equal(new PartyDecision.Revive(0, 2, item), request);
        var preview = run.Preview(request)!;
        Assert.True(run.Play(0, request));
        var payer = new PartyCampView(run, 0);
        var other = new PartyCampView(run, 1);
        var target = new PartyCampView(run, 2);
        Assert.Null(other.Reply(0));
        Assert.Null(other.Reply(1));
        foreach (var view in new[] { payer, target })
        {
            var frame = Layout.Render(view.Page, 0, 0, width, height, color: false);
            Assert.Contains(Rescues.Name(item), frame.Text);
            Assert.Contains("Ива", frame.Text);
            Assert.Contains("Огонь", frame.Text);
            Assert.Contains($"{preview.Life}/{preview.After.Life}", frame.Text);
            var text = string.Join("\n", view.Page.Details(0).Select(line => line.Text));
            Assert.Contains(item == Rescue.Seal ? "Штраф до конца похода" : "Штрафа нет", text);
            if (item == Rescue.Seal) Assert.Contains($"резерв {preview.Before.ReservedMana} → {preview.After.ReservedMana}", text);
            Assert.IsType<PartyDecision.Confirm>(view.Reply(0));
            Assert.IsType<PartyDecision.Decline>(view.Reply(1));
        }
        var review = new PartyCampView(run, 2, readOnly: true);
        Assert.Null(review.Reply(0));
        Assert.True(run.Play(2, target.Reply(1)!));
        Assert.False(run.Play(0, payer.Reply(0)!));
        Assert.Equal(1, run.Heroes[0].Count(item));
    }
}

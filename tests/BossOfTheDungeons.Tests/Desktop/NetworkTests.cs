using BossOfTheDungeons.Desktop.Network;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class NetworkTests
{
    [Fact]
    public void ADelayedReplyNeverReplacesANewerPushAndClosingWakesTheConsumer()
    {
        var feed = new RoomFeed();
        var empty = feed.Current;
        Assert.False(empty.Changed.IsCompleted);
        var first = new RoomView(Guid.NewGuid(), 1, 0, 3, 0, [], [new("guard", "Защита")]);
        var next = first with { Sequence = 4, Choices = [new("flask", "Фляга")] };
        feed.Publish(next);
        Assert.True(empty.Changed.IsCompletedSuccessfully);
        var current = feed.Current;
        feed.Publish(first);
        Assert.Same(next, feed.Current.View);
        Assert.False(current.Changed.IsCompleted);
        feed.Close();
        Assert.True(current.Changed.IsCompletedSuccessfully);
        Assert.True(feed.Current.Closed);
        feed.Publish(first with { Sequence = 5 });
        Assert.Same(next, feed.Current.View);
    }

    [Fact]
    public async Task InvalidPinStaysOnTheFormAndCancelClosesItWithoutJoining()
    {
        using var session = new NetworkSession(guest: "https://127.0.0.1:12345");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        async Task Until(Func<bool> done)
        {
            while (!done())
            {
                await Task.Delay(10, timeout.Token);
                session.Poll();
            }
        }
        await Until(() => session.Prompt != null);
        Assert.Equal("Отпечаток SHA-256", session.Prompt);
        session.Submit("123");
        await Until(() => session.Notice != null);
        Assert.Contains("64", session.Notice);
        Assert.Equal("123", session.DefaultValue);
        Assert.Null(session.Room);
        session.Back();
        await Until(() => session.Exiting);
    }
}

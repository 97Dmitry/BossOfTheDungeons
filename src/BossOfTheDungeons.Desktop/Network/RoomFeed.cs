using BossOfTheDungeons.Application.Rooms.Contracts;

namespace BossOfTheDungeons.Desktop.Network;

// A pushed update can race the reply to a command. Keep the highest sequence,
// including changes which did not advance the journal, and wake one consumer.
internal sealed class RoomFeed
{
    internal readonly record struct Snapshot(RoomView? View, bool Closed, Task Changed);

    private readonly Lock _gate = new();
    private TaskCompletionSource _change = NewSignal();
    private RoomView? _latest;
    private bool _closed;

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Snapshot Current
    {
        get { lock (_gate) return new(_latest, _closed, _change.Task); }
    }

    public void Publish(RoomView view)
    {
        lock (_gate)
        {
            if (_closed || _latest != null && _latest.Sequence >= view.Sequence) return;
            _latest = view;
            _change.TrySetResult();
            _change = NewSignal();
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            _closed = true;
            _change.TrySetResult();
        }
    }
}

namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    private TransferStamp? _offered;
    private byte[]? _copy;
    private bool Transferred => _journal?.Status == HostStatus.Transferred;
    private bool _acknowledged;

    private RoomSection TransferOptions(int seat)
    {
        if (Transferred)
        {
            var stamp = _journal!.Transfer!;
            return new RoomSection.Transferred(_run!.Heroes[stamp.To].Name, stamp.Generation,
                seat == stamp.To ? $"recover-{stamp.Id:N}" : null);
        }
        var offer = _offered!;
        return new RoomSection.Offering(_run!.Heroes[offer.To].Name, Revision,
            seat == offer.To ? $"receive-{offer.Id:N}" : null,
            seat == offer.To || seat == Owner ? $"cancel-{offer.Id:N}" : null);
    }

    private bool BeginTransfer(int to)
    {
        if (_format == null || _journal == null || _journal.Generation == int.MaxValue) return false;
        var waiting = _journal.PrepareTransfer(to, Guid.NewGuid());
        byte[] copy = _format.Encode(waiting);
        if (copy.Length > JournalBlock.Limit) return false;
        _copy = copy;
        _offered = waiting.Transfer;
        ClearSignals();
        _discussion = null;
        _vote = Guid.NewGuid();
        foreach (var member in _seats) member.CloseSection();
        ClearResumptions();
        return true;
    }

    private void CancelTransfer()
    {
        _offered = null;
        _copy = null;
    }

    private bool Recipient(string connection, TransferStamp? stamp) =>
        !_stopped && !string.IsNullOrEmpty(connection) && stamp != null &&
        stamp == (Transferred ? _journal!.Transfer : _offered) && _seats[stamp.To].Connection == connection;

    public JournalBlock? Download(string connection, TransferStamp stamp, int offset)
    {
        lock (_gate)
        {
            if (!Recipient(connection, stamp) || _copy == null || (uint)offset >= _copy.Length) return null;
            return new(_copy.Length, _copy[offset..Math.Min(_copy.Length, offset + JournalBlock.Size)]);
        }
    }

    // Only the admitted recipient's RPC receives the permission. A broadcast
    // of the state change, or possession of the stamp, never authorizes play.
    public TransferStamp? Ready(string connection, TransferStamp stamp)
    {
        lock (_gate)
        {
            if (!Recipient(connection, stamp)) return null;
            if (Transferred) return stamp;
            bool saved = Persist(_journal!.Relinquish(stamp), _run!);
            CancelTransfer();
            if (saved)
            {
                foreach (var seat in _seats) seat.RevokeReturn();
                foreach (var applicant in _applicants.ToArray()) Reject(applicant);
            }
            Publish();
            return saved ? stamp : null;
        }
    }

    public bool Acknowledge(string connection, TransferStamp stamp)
    {
        lock (_gate)
        {
            if (!Transferred || !Recipient(connection, stamp)) return false;
            if (!_acknowledged)
            {
                _acknowledged = true;
                Updated?.Invoke(Local, new(Attempt, Generation, Revision, ++_sequence, -1,
                    ["Новый хост подтвердил передачу. Попросите у него новое приглашение."], []));
            }
            return true;
        }
    }
}

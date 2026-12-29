using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Network;

internal sealed partial class PartyRoom
{
    private TransferStamp? _offered;
    private byte[]? _copy;
    private bool Transferred => _journal?.Status == HostStatus.Transferred;
    private bool _acknowledged;

    private void TransferOptions(int seat, List<string> lines, List<MenuChoice> choices)
    {
        if (Transferred)
        {
            var stamp = _journal!.Transfer!;
            lines.Add($"Передано · {_run!.Heroes[stamp.To].Name} · поколение {stamp.Generation}. Игра здесь закрыта.");
            lines.Add("При обрыве повторите доставку с этим же файлом. Для игры получите новое приглашение.");
            if (seat == stamp.To) choices.Add(new($"recover-{stamp.Id:N}", "Повторить доставку разрешения"));
        }
        else if (_offered is { } offered)
        {
            lines.Add($"Пауза. Передача хоста · {_run!.Heroes[offered.To].Name} · ревизия {Revision}.");
            lines.Add("Получатель увидит имена, сид и всю историю решений, включая покупки и награды.");
            if (seat == offered.To)
                choices.Add(new($"receive-{offered.Id:N}", "Принять хост и хранить журнал"));
            if (seat == offered.To || seat == Owner)
                choices.Add(new($"cancel-{offered.Id:N}", "Отменить передачу"));
        }
    }

    private bool BeginTransfer(int to)
    {
        if (_journal!.Generation == int.MaxValue) return false;
        var waiting = _journal.PrepareTransfer(to, Guid.NewGuid());
        using var buffer = new MemoryStream();
        waiting.Write(buffer);
        if (buffer.Length > JournalBlock.Limit) return false;
        _copy = buffer.ToArray();
        _offered = waiting.Transfer;
        _discussion = null;
        _vote = Guid.NewGuid();
        Array.Clear(_sections);
        Array.Clear(_resumed);
        return true;
    }

    private void CancelTransfer()
    {
        _offered = null;
        _copy = null;
    }

    private bool Recipient(string connection, TransferStamp? stamp) =>
        !_stopped && !string.IsNullOrEmpty(connection) && stamp != null &&
        stamp == (Transferred ? _journal!.Transfer : _offered) && _connections[stamp.To] == connection;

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
                Array.Clear(_tickets);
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
                    ["Новый хост подтвердил приём. Сервер закрыт. Запросите новое приглашение."], []));
            }
            return true;
        }
    }
}

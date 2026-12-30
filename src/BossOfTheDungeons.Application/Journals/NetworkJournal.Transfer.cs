namespace BossOfTheDungeons.Application.Journals;

public enum HostStatus { Active, Waiting, Transferred }

public sealed record TransferStamp(Guid Id, Guid AttemptId, int Revision, int Generation, int From, int To, string Digest);

public sealed partial record NetworkJournal
{
    // The source is frozen by the room while this independent copy is offered.
    // The durable owner changes only when both sides write their transition.
    public NetworkJournal PrepareTransfer(int to, Guid id)
    {
        if (Status != HostStatus.Active || id == Guid.Empty || Transfer?.Id == id ||
            Generation == int.MaxValue || to == HostSeat || (uint)to >= Roster.Count)
            throw new InvalidDataException("Нельзя начать передачу этому участнику.");
        var stamp = new TransferStamp(id, AttemptId, Revision, Generation + 1, HostSeat, to, "");
        return this with { Status = HostStatus.Waiting, Transfer = Seal(stamp) };
    }

    public NetworkJournal Relinquish(TransferStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        if (Status == HostStatus.Transferred && stamp == Transfer) return this;
        if (PrepareTransfer(stamp.To, stamp.Id).Transfer != stamp)
            throw new InvalidDataException("Получатель подтвердил другую передачу.");
        return this with { Status = HostStatus.Transferred, Transfer = stamp };
    }

    // Only call after receiving explicit permission over the authenticated link.
    // Possession of a Waiting file alone does not grant permission to continue.
    public NetworkJournal Activate(TransferStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        if (stamp != Transfer || Status == HostStatus.Transferred)
            throw new InvalidDataException("Разрешение не соответствует ожидаемой передаче.");
        if (Status == HostStatus.Active) return this;
        return this with { Status = HostStatus.Active, Generation = stamp.Generation, HostSeat = stamp.To };
    }

    // A stale active in-memory instance cannot write through a durable release.
    // The caller holds the session lock across the read, check and replacement.
    public bool CanReplace(NetworkJournal previous)
    {
        if (previous.Status == HostStatus.Transferred) return false;
        if (previous.Status == HostStatus.Waiting)
            return Status == HostStatus.Active && Transfer != null && previous.Activate(Transfer).Digest == Digest;
        if (Status == HostStatus.Transferred)
            return Transfer != null && previous.Relinquish(Transfer).Digest == Digest;
        if (Status != HostStatus.Active || Revision <= previous.Revision) return false;
        var prefix = this with { Commits = [.. Commits.Take(previous.Revision)] };
        return previous.Digest == prefix.Digest;
    }

    private void ValidateOwner()
    {
        if (Transfer is not { } stamp)
        {
            if (Generation != 1 || HostSeat != 0 || Status != HostStatus.Active)
                throw new InvalidDataException("В журнале отсутствуют данные передачи.");
            return;
        }
        bool active = Status == HostStatus.Active;
        if (!Enum.IsDefined(Status) || stamp.Id == Guid.Empty || stamp.AttemptId != AttemptId ||
            stamp.Generation < 2 || stamp.Generation == 2 && stamp.From != 0 ||
            (uint)stamp.From >= Roster.Count || (uint)stamp.To >= Roster.Count || stamp.From == stamp.To ||
            (uint)stamp.Revision > Revision || !active && stamp.Revision != Revision ||
            HostSeat != (active ? stamp.To : stamp.From) ||
            Generation != (active ? stamp.Generation : stamp.Generation - 1) ||
            Seal(stamp) != stamp)
            throw new InvalidDataException("Получатель, ревизия или состояние передачи не совпали.");
    }

    // A previous activation remains verifiable even after more turns and deaths.
    // Bind the receipt to the exact prefix and its independently replayed result.
    private TransferStamp Seal(TransferStamp stamp)
    {
        var run = ReplayThrough(stamp.Revision);
        if (!run.Alive(stamp.To)) throw new InvalidDataException("Выберите участника с живым героем.");
        return stamp with { Digest = _integrity.TransferDigest(this, stamp, run) };
    }
}

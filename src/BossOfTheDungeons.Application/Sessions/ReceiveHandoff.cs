namespace BossOfTheDungeons.Application.Sessions;

// The recipient must own a verified waiting copy before requesting permission.
// Until the durable activation is confirmed, a retry uses the original stamp.
public sealed class ReceiveHandoff(IHandoffStore store, IJournalFormat format, IHandoffSource source)
{
    private TransferStamp? _activated;
    public bool PermissionRequested { get; private set; }
    public bool Activated => _activated != null;
    public bool ArchiveFailed { get; private set; }

    public static TransferStamp? Match(RoomView view, NetworkJournal? recovery)
    {
        if (view.Transferred != (recovery != null) || recovery?.Status == HostStatus.Transferred) return null;
        var stamp = recovery == null ? view.Offer : recovery.Transfer;
        return stamp != null && stamp.AttemptId == view.Attempt && stamp.Revision == view.Revision &&
            stamp.Generation == view.Generation + 1 && stamp.To == view.Seat ? stamp : null;
    }

    public async Task<NetworkJournal> PrepareAsync(TransferStamp stamp, NetworkJournal? recovery, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (recovery != null)
        {
            if (recovery.Status == HostStatus.Transferred || recovery.Transfer != stamp)
                throw new InvalidDataException("Для повторной доставки нужна копия этой передачи.");
            return recovery;
        }
        var copy = format.Decode(await source.DownloadAsync(stamp, token));
        if (copy.Status != HostStatus.Waiting || copy.Transfer != stamp)
            throw new InvalidDataException("Копия относится к другой передаче.");
        token.ThrowIfCancellationRequested();
        store.CreateNetwork(copy);
        if (store.ReadNetwork()?.Digest != copy.Digest) throw new InvalidDataException();
        return copy;
    }

    public async Task<bool> ActivateAsync(NetworkJournal copy, CancellationToken token)
    {
        var stamp = copy.Transfer ?? throw new InvalidDataException();
        if (copy.Status == HostStatus.Transferred || store.ReadNetwork()?.Digest != copy.Digest)
            throw new InvalidDataException("Копия журнала изменилась.");
        // Ready can permanently close the previous journal. From here on, finish
        // saving any permission received even if the player cancels meanwhile.
        token.ThrowIfCancellationRequested();
        PermissionRequested = true;
        if (await source.ReadyAsync(stamp) != stamp) return false;
        var active = copy.Activate(stamp);
        if (copy.Status == HostStatus.Waiting)
        {
            try { store.WriteNetwork(active); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // A failed acknowledgement may follow an atomic replacement.
                if (store.ReadNetwork()?.Digest != active.Digest) throw;
            }
        }
        var verified = store.ReadForReview();
        if (verified?.Network?.Digest != active.Digest || verified.Party == null) throw new InvalidDataException();
        _activated = stamp;
        var archive = new RunArchive(store);
        archive.Update(verified.Party, active);
        ArchiveFailed = archive.Error != null;
        return true;
    }

    public Task<bool> AcknowledgeAsync() => source.AcknowledgeAsync(_activated ??
        throw new InvalidOperationException("Сначала нужно проверить активный журнал."));
}

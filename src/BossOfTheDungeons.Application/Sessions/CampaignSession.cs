using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Application.Sessions;

public enum DecisionStatus { Unavailable, Accepted, JournalFull, ExitReserved, InsufficientSpace }

public readonly record struct DecisionResult(DecisionStatus Status, int RequiredEntries = 0);

// One lease covers loading, all checkpoints, and the final retry. A failed
// checkpoint leaves the accepted decision in memory. Flush never replays it.
public sealed class CampaignSession : IDisposable
{
    private readonly ICampaignStore? _store;
    private readonly IDisposable? _lease;
    private bool _disposed;

    public Campaign? Current { get; private set; }
    public RunArchive? Archive { get; }
    public string? LoadError { get; private set; }
    public string? SaveError { get; private set; }
    public bool RequiresReplacement => Current != null || LoadError != null;

    private CampaignSession(ICampaignStore? store)
    {
        if (store == null) return;
        _store = store;
        Archive = new RunArchive(store);
        _lease = store.OpenSession();
        try
        {
            Archive.Load();
            Current = store.Read();
        }
        catch (Exception error) when (StorageFailure(error))
        {
            LoadError = error.Message;
        }
        catch
        {
            _lease.Dispose();
            throw;
        }
    }

    public static CampaignSession Open(ICampaignStore? store = null) => new(store);

    public static CampaignSession InMemory(Campaign campaign) => new(null) { Current = campaign };

    public bool Start(string name, CharacterClassEnum heroClass, int seed, RunRules rules = default, bool replace = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (RequiresReplacement && !replace) return false;
        Current = Campaign.Start(name, heroClass, seed, rules);
        LoadError = null;
        Checkpoint(Current);
        return true;
    }

    public DecisionResult Play(Decision decision)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Current is not { } run) return new(DecisionStatus.Unavailable);

        // Reserve entry and one flask per main action. Replay enforces only
        // the absolute limit. An expedition must leave room to extract cargo.
        const int FightBudget = 1 + 2 * Initiative.MaxActions;
        int needed = decision switch
        {
            Decision.Enter => FightBudget,
            Decision.Cache or Decision.Bargain or Decision.Testimony => FightBudget + 1,
            Decision.Venture or Decision.Trial => FightBudget + 1,
            Decision.SwitchSkills when run.State == CampaignState.Crossroads => 2,
            _ => 1
        };
        if (run.DecisionsLeft == 0) return new(DecisionStatus.JournalFull);
        if (run.DecisionsLeft < needed)
            return decision is Decision.SwitchSkills ? new(DecisionStatus.ExitReserved)
                : new(DecisionStatus.InsufficientSpace, needed);
        if (!run.Play(decision)) return new(DecisionStatus.Unavailable);

        Checkpoint(run);
        return new(DecisionStatus.Accepted);
    }

    public bool Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (SaveError != null && Current != null) Checkpoint(Current);
        return SaveError == null;
    }

    private void Checkpoint(Campaign run)
    {
        if (_store == null) return;
        try
        {
            _store.Write(run);
            SaveError = null;
        }
        catch (Exception error) when (StorageFailure(error))
        {
            SaveError = error.Message;
            return;
        }

        // A chronicle failure must never mark a durable journal as unsaved.
        Archive!.Update(run);
    }

    private static bool StorageFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lease?.Dispose();
    }
}

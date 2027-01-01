using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    private void Publish()
    {
        long sequence = ++_sequence;
        foreach (var seat in _seats) seat.Publish(sequence);
        foreach (int i in Seats.Where(Present))
            Updated?.Invoke(_seats[i].Connection!, View(i));
    }

    private RoomView View(int seat)
    {
        if (_practice != null) return PracticeView(seat);
        var (lines, choices) = _board.Present(Sections(seat));
        var last = _requests.Last(seat);
        var run = Shown;
        // A winning or fatal action has already closed the battle. Keep its
        // public frame for this revision without presenting a playable fight.
        var final = run is { Battle: null, LastBattle: { } ended, ResolvedCombat: true }
            ? RoomBattle.Capture(ended, Present) : null;
        return new(Attempt, Generation, Revision, _seats[seat].Sequence, seat, lines, choices, _seats[seat].Ticket,
            last?.Id, last?.Revision, _offered?.To == seat ? _offered : null, Transferred,
            run?.Battle is { } battle ? CombatFrame(run, battle) : null, final, _workshop?.Mod,
            run?.CurrentHall?.Name, _paused || Transferred || _offered != null || _stopped
                ? null : RoomStory.Capture(run, _seats[seat].Section));
    }

    private RoomBattle CombatFrame(PartyCampaign run, PartyBattle battle)
    {
        var plan = run.Pending?.Decision is PartyDecision.Brace request ? run.Preview(request) : null;
        return RoomBattle.Capture(battle, Present, run.ResolvedCombat) with
        {
            Signals = [.. Marks],
            DeclinedBy = _declinedBy,
            Brace = plan == null ? null : new(plan.Seat, plan.Partner, plan.Cost, plan.ActorBarrier, plan.PartnerBarrier)
        };
    }

    private IEnumerable<RoomSection> Admissions(int seat)
    {
        if (seat == Owner && !_stopped)
            foreach (var a in _applicants)
                yield return new RoomSection.Admission(a.Member, a.Code, $"allow-{a.Id:N}", $"deny-{a.Id:N}");
    }

    private IEnumerable<RoomSection> Sections(int seat)
    {
        if (_stopped || _writeError != null) yield return new RoomSection.Warning(_stopped, _writeError);
        foreach (var admission in Admissions(seat)) yield return admission;

        if (Shown is not { } run)
        {
            bool full = !_stopped && Seats.All(Present);
            yield return new RoomSection.Lobby(_lobby.Roster, _lobby.Confirmed,
                full && !_lobby.Confirmed[seat] ? $"ready-{_vote:N}" : null, full ? $"reset-{_vote:N}" : null,
                _workshop?.Mod, _workshop?.Name, _seed);
            yield break;
        }

        yield return new RoomSection.Host(run.Heroes[Owner].Name, Generation, Attempt);
        if (Revision > 0)
        {
            var last = Commits[^1];
            yield return new RoomSection.Applied(run.Heroes[last.Seat].Name, Revision, last.Seat == seat ? last.ActionId : null);
            if (last.Decisions[0] is PartyDecision.Brace pair)
                yield return new RoomSection.Braced(run.Heroes[pair.Seat].Name, run.Heroes[pair.Partner].Name, BracePlan.ManaCost);
        }
        if (_declinedBy is int declined) yield return new RoomSection.Declined(run.Heroes[declined].Name);
        var viewer = _seats[seat];
        yield return new RoomSection.Field(_board.Describe(run, seat, viewer.BagPage, viewer.Section),
            [.. Seats.Where(i => !Present(i)).Select(i => run.Heroes[i].Name)]);
        if (_stopped) yield break;

        if (Transferred || _offered != null)
        {
            yield return TransferOptions(seat);
            yield break;
        }
        if (_paused)
        {
            bool resume = Living.All(Present) && run.Alive(seat) && !viewer.Resumed;
            yield return new RoomSection.Pause([.. Living.Where(i => _seats[i].Resumed).Select(i => run.Heroes[i].Name)],
                resume ? $"resume-{_vote:N}" : null);
        }
        else if (run.Pending is { } proposal)
        {
            yield return new RoomSection.Vote(proposal.Waiting.Contains(seat) ? $"yes-{_vote:N}" : null,
                proposal.Required.Contains(seat) || proposal.Decision.Seat == seat ? $"no-{_vote:N}" : null);
        }
        else
        {
            var (previous, next) = BagNavigation(run, seat);
            yield return new RoomSection.Actions(viewer.Section == null ? null : "section-back", PageKey(previous), PageKey(next),
                [.. _board.Sections(run, seat, viewer.BagPage, viewer.Section)],
                [.. Available(run, seat).Select(c => new MenuChoice(c.Id, c.Label)), .. _board.Fittings(run, seat, viewer.Section)]);
        }

        if (run.Battle != null && !_paused)
            yield return new RoomSection.Signals([.. Marks.Select(m => (run.Heroes[m.Seat].Name, m.Enemy, m.Ready))],
                [.. SignalChoices(run, seat)]);
        if (seat == Owner && _workshop == null)
            yield return new RoomSection.TransferTargets([.. Living.Where(i => i != Owner && Present(i))
                .Select(i => ($"handoff:{i}", run.Heroes[i].Name))]);
    }

    private (int? Previous, int? Next) BagNavigation(PartyCampaign run, int seat)
    {
        if (run.State != CampaignState.Camp || !run.Alive(seat)) return (null, null);
        int page = _seats[seat].BagPage;
        return (page > 0 ? page - 1 : null, page < _board.LastBagPage(run.Heroes[seat]) ? page + 1 : null);
    }

    private static string? PageKey(int? page) => page == null ? null : $"bag:{page}";

    private int? RequestedPage(PartyCampaign run, int seat, string action)
    {
        if (!action.StartsWith("bag:", StringComparison.Ordinal)) return null;
        var (previous, next) = BagNavigation(run, seat);
        if (action == PageKey(previous)) return previous;
        return action == PageKey(next) ? next : null;
    }

    private IEnumerable<BoardChoice> Available(PartyCampaign run, int seat) =>
        _board.Choices(run, seat, _seats[seat].BagPage, _seats[seat].Section)
            .Where(c => c.Decision switch
            {
                PartyDecision.Revive revival => Present(revival.To),
                PartyDecision.Brace pair => Present(pair.Partner),
                _ => true
            });
}

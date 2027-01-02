using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public TalentFilter? Filter { get; private set; }
    public TalentOverview? TalentChart { get; private set; }

    public void BeginTalentSearch(bool availableOnly = false)
    {
        Filter = new TalentFilter(Selected);
        if (availableOnly) Filter.Update(this, "", "│", 0, toggle: true);
    }

    public void EndTalentSearch(bool cancel)
    {
        if (Filter is not { } filter) return;
        if (cancel) Select(filter.Origin);
        else if (filter.Matches.Length == 0) return;
        else TalentChart?.Reveal(CurrentBranch);
        Filter = null;
    }

    public void OpenTalentChart(bool links = false)
    {
        TalentChart = new TalentOverview(Selected, Run!.Hero);
        if (links) TalentChart.Link = 2;
    }

    public void CloseTalentChart(bool cancel)
    {
        if (cancel && TalentChart != null) Select(TalentChart.Origin);
        TalentChart = null;
    }

    public int TalentZoom { get; private set; } = 100;
    public void ZoomTalents(int delta) => TalentZoom = Math.Clamp(TalentZoom + 20 * Math.Sign(delta), 80, 120);

    // Every branch is laid out in the same order, although the talent IDs are not contiguous.
    public int BranchIndex => Selected / Talents.Branches[0].Nodes.Length;
    public TalentBranch CurrentBranch => Talents.Branches[BranchIndex];
    public int BranchRow => Selected % CurrentBranch.Nodes.Length;

    public void GoToClassBranch() => VisitBranch(Talents.Start(Run!.Hero.Class));

    public void ShiftArea(int delta)
    {
        var areas = Talents.Areas;
        int index = areas.IndexOf(Talents.AreaOf(CurrentBranch));
        VisitBranch(Talents.Start(areas[(index + delta + areas.Length) % areas.Length].Class));
    }

    public void FollowLink(int direction) => TakeLink(direction < 0 ? 0 : 1);

    public void TakeLink(int index)
    {
        var links = Talents.Neighbours(CurrentBranch);
        if ((uint)index >= links.Length) return;
        var neighbour = links[index];
        bool showJunction = TalentChart != null || Talents.CanReach(neighbour.Junction, Run!.Hero.Learned);
        VisitBranch(neighbour, showJunction ? 1 : 0);
    }

    public void VisitBranch(TalentBranch branch, int row = 0)
    {
        Select(Growth.FirstNode(branch) + row);
        TalentChart?.Reveal(branch);
    }

    public void MoveInChart(int delta)
    {
        if (TalentChart == null) return;
        int count = CurrentBranch.Nodes.Length;
        int total = count + Talents.Neighbours(CurrentBranch).Length;
        int selected = TalentChart.Link < 0 ? BranchRow : count + TalentChart.Link;
        int next = (selected + delta + total) % total;
        if (next < count) VisitBranch(CurrentBranch, next);
        else TalentChart.Link = next - count;
    }

    private void ChangeBranch(int delta) => Move(delta * Talents.Branches[0].Nodes.Length);
}

internal sealed class TalentFilter(int origin)
{
    public int Origin => origin;
    public string Draft { get; private set; } = "│";
    public int[] Matches { get; private set; } = [];
    public int Position { get; private set; }
    public bool AvailableOnly { get; private set; }
    public int Visible => Math.Min(5, Matches.Length);
    public int First => Math.Clamp(Position - Visible / 2, 0, Matches.Length - Visible);
    private string _query = "";

    public void Update(Journey game, string query, string draft, int delta, bool toggle = false)
    {
        Draft = draft;
        if (toggle) AvailableOnly = !AvailableOnly;
        if (_query != query || toggle)
        {
            _query = query;
            var found = TalentSearch.Find(query, AvailableOnly ? game.Run!.Hero : null).ToHashSet();
            Matches = [.. Enumerable.Range(0, game.Choices.Count)
                .Where(i => game.Choices[i].Order is Decision.Learn learn && found.Contains(learn.Talent))];
            Position = 0;
        }
        int count = Matches.Length;
        if (count > 0) Position = (Position + delta % count + count) % count;
        game.Select(count == 0 ? Origin : Matches[Position]);
    }
}

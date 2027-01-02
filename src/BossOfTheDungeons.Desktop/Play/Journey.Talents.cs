using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public TalentFilter? Filter { get; private set; }

    public void BeginTalentSearch() => Filter = new TalentFilter(Selected);

    public void EndTalentSearch(bool cancel)
    {
        if (Filter is not { } filter) return;
        if (cancel) Select(filter.Origin);
        else if (filter.Matches.Length == 0) return;
        Filter = null;
    }

    public int TalentZoom { get; private set; } = 100;
    public void ZoomTalents(int delta) => TalentZoom = Math.Clamp(TalentZoom + 20 * Math.Sign(delta), 80, 120);

    // Every branch is laid out in the same order, although the talent IDs are not contiguous.
    public int BranchIndex => Selected / Talents.Branches[0].Nodes.Length;

    public void GoToClassBranch() => Select(Growth.FirstNode(Talents.Start(Run!.Hero.Class)));

    public void FollowLink(int direction)
    {
        var neighbour = Talents.Neighbours(Talents.Branches[BranchIndex])[direction < 0 ? 0 : 1];
        bool open = Talents.CanReach(neighbour.Junction, Run!.Hero.Learned);
        Select(Growth.FirstNode(neighbour) + (open ? 1 : 0));
    }

    private void ChangeBranch(int delta) => Move(delta * Talents.Branches[0].Nodes.Length);
}

internal sealed class TalentFilter(int origin)
{
    public int Origin => origin;
    public string Draft { get; private set; } = "│";
    public int[] Matches { get; private set; } = [];
    public int Position { get; private set; }
    public int Visible => Math.Min(5, Matches.Length);
    public int First => Math.Clamp(Position - Visible / 2, 0, Matches.Length - Visible);
    private string _query = "";

    public void Update(Journey game, string query, string draft, int delta)
    {
        Draft = draft;
        if (_query != query)
        {
            _query = query;
            var found = TalentSearch.Find(query).ToHashSet();
            Matches = [.. Enumerable.Range(0, game.Choices.Count)
                .Where(i => game.Choices[i].Order is Decision.Learn learn && found.Contains(learn.Talent))];
            Position = 0;
        }
        int count = Matches.Length;
        if (count > 0) Position = (Position + delta % count + count) % count;
        game.Select(count == 0 ? Origin : Matches[Position]);
    }
}

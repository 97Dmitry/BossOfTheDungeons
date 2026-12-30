using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public int TalentZoom { get; private set; } = 100;
    public void ZoomTalents(int delta) => TalentZoom = Math.Clamp(TalentZoom + 20 * Math.Sign(delta), 80, 120);

    // Every branch is laid out in the same order, although the talent IDs are not contiguous.
    public int BranchIndex => Selected / Talents.Branches[0].Nodes.Length;

    private void ChangeBranch(int delta) => Move(delta * Talents.Branches[0].Nodes.Length);
}

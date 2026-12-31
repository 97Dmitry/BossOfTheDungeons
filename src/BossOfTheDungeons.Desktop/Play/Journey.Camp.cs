using BossOfTheDungeons.Domain.Campaigns;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public CampWalk Courtyard { get; } = new();
    public string Gate { get; private set; } = "";
    public Choice? AtWell { get; private set; }
    public StoryPage? AtGate { get; private set; }

    public void ReadNames()
    {
        if (Exiting || Screen != Screen.Camp || AtGate == null) return;
        Courtyard.Map(Courtyard.MapOpen);
        Navigate(Choices.Single(row => row.Story != null).Open!());
    }

    private void Arrive(Campaign run)
    {
        Courtyard.Arrive(run.DisplayDepth);
        Gate = run.Atlas == null ? Dungeon.Gate(run.Seed, run.DisplayDepth) : "";
    }

    public void AdvanceCamp(Vector2 input, float elapsed, bool still)
    {
        if (Screen == Screen.Camp && !Exiting && Courtyard.Advance(input, elapsed, still) is { } site)
            Visit(site);
    }

    public void Visit(CampSite site)
    {
        if (Screen != Screen.Camp || Exiting) return;
        if (site == CampSite.Gate)
        {
            Courtyard.Map(true);
            Select(0);
            return;
        }
        for (int i = 0; i < Choices.Count; i++)
        {
            if (Choices[i].Site != site) continue;
            Courtyard.Map(Courtyard.MapOpen);
            Select(i);
            // Walking can open a service, but never pays or enters a fight.
            if (Current.Open != null && Current.Blocked == null) Confirm();
            else Courtyard.Map(true);
            return;
        }
    }
}

using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Desktop.Rendering;

// Rows on the hero sheets are walk, run, attack, defence/recoil and fall.
// A foe strip contains stride, wind-up, release, recoil, collapse and death.
internal static class Frames
{
    public const int Ready = 15, Wait = -1;
    public const int Chase = 6;

    public static int Walk(float distance, bool moving, bool still) =>
        moving && !still ? (int)(distance / 24) % 5 : Ready;

    public static int Portrait(float seconds, bool still) => still ? 0 : (seconds % 5.2f) switch
    {
        < 1.75f => 0,
        < 1.96f => 1,
        < 2.08f => 2,
        < 3.64f => 3,
        < 3.76f => 2,
        < 4.12f => 1,
        _ => 0
    };

    public static int Sample(CombatFilm film, int slot)
    {
        float time = film.Time;
        bool hero = slot < 0;
        float hurt = float.PositiveInfinity;
        foreach (var mark in film.Marks)
        {
            if (mark.At > time) break;
            if (mark.Target != slot) continue;
            float age = time - mark.At;
            if (mark.Event.Kind == EventKind.Death)
                return hero ? age switch
                {
                    < .05f => 18,
                    < .105f => 20,
                    < .16f => 21,
                    < .215f => 22,
                    < .28f => 23,
                    _ => 24
                } : age switch { < .085f => 3, < .21f => 4, _ => 5 };
            if (mark.Hurts) hurt = age;
        }
        if (hurt < .24f)
            return hero ? hurt switch { < .048f => 17, < .119f => 18, < .195f => 19, _ => 17 } : 3;

        var clip = film.Current;
        if (slot != clip.Actor && !(clip.Gesture == Gesture.Brace && slot == clip.Target))
            return hero ? Ready : Wait;
        return Action(clip, time);
    }

    public static int Action(ActionClip clip, float time)
    {
        bool hero = clip.Actor < 0;
        float t = clip.Progress(time);
        if (t is <= 0 or >= 1) return hero ? Ready : Wait;
        if (clip.Crossing(time, out float distance)) return 5 + (int)((distance * .5f - MathF.Floor(distance * .5f)) * 5);
        if (clip.Melee && (time < clip.Arrival || time > clip.Departure))
        {
            // A stride covers two foot plants. Reversing the same distance
            // cycle lets the character back away without turning its back.
            float strides = clip.Approach(time) * clip.Steps * .5f;
            float cycle = strides - MathF.Floor(strides);
            if (hero) return 5 + (int)(cycle * 5);
            return Chase + (int)(cycle * 6);
        }
        if (clip.Gesture == Gesture.Stagger) return 3;
        if (clip.Gesture is Gesture.Guard or Gesture.Brace or Gesture.Drink or Gesture.Mend)
        {
            if (t is < .09f or > .86f) return hero ? Ready : Wait;
            if (!hero) return 1;
            return clip.Gesture is Gesture.Guard or Gesture.Brace ? 16 : 10;
        }

        var (phase, hit) = clip.StrikeTiming(time);
        if (!hero)
            return phase switch
            {
                < .09f => 0,
                _ when phase < (clip.Melee ? .48f : .30f) => 1,
                < .77f => 2,
                < .93f => 0,
                _ => Wait
            };
        if (!clip.Melee)
            return phase switch
            {
                < .08f => 10,
                < .18f => 11,
                < .32f => 12,
                _ when clip.Gesture == Gesture.Bow && phase >= .60f => 14,
                < .85f => 13,
                _ => 14
            };
        bool rising = hit % 2 == 1;
        return phase switch
        {
            < .16f => rising ? 14 : 10,
            < .46f when clip.Style == AttackStyle.Rush => 16,
            < .46f when clip.Style == AttackStyle.Thrust => 10,
            < .46f => rising ? 12 : 11,
            < .68f => 13,
            < .84f => rising ? 11 : 12,
            _ => 14
        };
    }
}

using BossOfTheDungeons.Desktop.Rendering;

namespace BossOfTheDungeons.Desktop.Audio;

internal static partial class Score
{
    public static byte[] Ambience(Region region)
    {
        var mix = new Mix(12, 731 + (int)region);
        mix.Air(0, 9.5, 65, 570, 1, .32);
        mix.Air(5.5, 10, 58, 370, 1.15, .41);
        switch (region)
        {
            case Region.Gates:
                Chain(mix, 1.33, .09);
                Chain(mix, 8.67, .06);
                break;
            case Region.Bridges:
                mix.Air(.61, 8.8, 320, 1640, .6, .36);
                mix.Sweep(5.71, 1.7, 344, 257, .065);
                mix.Sweep(6.39, .74, 270, 307, .06);
                break;
            case Region.Mines:
                Embers(mix, 0, 12, .43);
                Chime(mix, 4.81, 367, 1.2, .085);
                Chime(mix, 5.84, 357, 1, .065);
                break;
            case Region.Cathedral:
                Chime(mix, .77, 116.54, 7.7, .12);
                Chime(mix, 7.82, 174.61, 5.3, .075);
                break;
            case Region.Crypt:
                mix.Tone(9.4, 7.5, 164.81, .08, 1, 2.4);
                mix.Tone(2.7, 10, 165.6, .08, 1, 3.8);
                mix.Air(4.44, 1.78, 880, 3150, .13, .36);
                break;
            case Region.Eclipse:
                mix.Air(3.92, 6, 27, 119, 3.2);
                mix.Sweep(4.18, 3.57, 98, 36, .12);
                break;
            case Region.Atlas:
                for (int i = 0; i < 16; i++)
                    mix.Tone(i * .75, .12, i % 2 == 0 ? 812 : 644, .055);
                Chime(mix, 10, 349.23, 3.5, .058);
                break;
            case Region.Trial:
                mix.Tone(1.59, 5, 138.6, .13, 1, 1.46);
                mix.Tone(3.23, 6, 207.65, .1, 1, 1.5);
                Chain(mix, 10.96, .105);
                break;
            case Region.Flooded:
                mix.Air(3, 10, 820, 4000, .27, .38);
                foreach (double at in new[] { .77, 2.8, 5.54, 5.98, 9.47 })
                {
                    mix.Sweep(at, .103, 440 + 21 * at, 1200, .14);
                    mix.Tone(at + .022, .62, 805 + 21 * at, .048);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(region));
        }
        return mix.Pcm(.063, .36f);
    }

    public static byte[] Effect(Cue cue)
    {
        double seconds = cue switch
        {
            Cue.Step => .19,
            Cue.Hit => .27,
            Cue.Block => .44,
            Cue.Shock => .38,
            Cue.Death or Cue.Interrupt or Cue.Burn or Cue.Heal => .61,
            Cue.Gate or Cue.Phase or Cue.Revive => 1.2,
            Cue.Bell => 2.6,
            _ => throw new ArgumentOutOfRangeException(nameof(cue))
        };
        var mix = new Mix(seconds, 305 + (int)cue, loop: false);
        switch (cue)
        {
            case Cue.Hit:
                mix.Air(0, .1, 470, 4500, 1, .33);
                mix.Sweep(.036, .18, 250, 58, 1.42);
                mix.Air(.034, .16, 280, 6500, .81);
                break;
            case Cue.Block:
                mix.Air(0, .064, 620, 5200, .72);
                Chime(mix, 0, 557, .38, .56);
                mix.Tone(0, .27, 166, .82);
                break;
            case Cue.Death:
                mix.Sweep(.01, .52, 209, 44, .7);
                mix.Air(.03, .52, 140, 1230, 2.21);
                break;
            case Cue.Bell:
                Chime(mix, 0, 146.83, 2.55, .81);
                mix.Tone(.008, 2.52, 73.415, .48, 3);
                mix.Tone(.004, 1.77, 221, .57, 4);
                break;
            case Cue.Burn:
                Embers(mix, 0, .51, 1);
                mix.Air(0, .61, 144, 850, 3, .21);
                break;
            case Cue.Interrupt:
                mix.Sweep(0, .14, 1890, 370, .6);
                mix.Air(.05, .23, 820, 4900, 1.18);
                mix.Tone(.082, .32, 259, .91);
                break;
            case Cue.Phase:
                Drum(mix, 0, 1);
                mix.Sweep(0, .44, 210, 588, .48);
                Chime(mix, .19, 293.66, 1, .65);
                Chime(mix, .32, 440, .84, .45);
                break;
            case Cue.Step:
                mix.Tone(0, .11, 92, .56);
                mix.Air(.01, .17, 127, 980, 1.14);
                mix.Air(.065, .07, 1300, 3200, .34);
                break;
            case Cue.Gate:
                Chain(mix, 0, .29);
                Drum(mix, .54, 1);
                mix.Air(.53, .67, 74, 611, 3.26);
                break;
            case Cue.Heal:
                Pluck(mix, 0, 523.25, .48, .62);
                Pluck(mix, .121, 659.26, .46, .71);
                break;
            case Cue.Shock:
                for (int i = 0; i < 5; i++)
                {
                    mix.Air(i * .05, .064, 1300, 6500, .86);
                    mix.Sweep(i * .05, .12, 788 + 56 * i, 144, .48);
                }
                break;
            case Cue.Revive:
                Chime(mix, 0, 392, 1.16, .69);
                Chime(mix, .16, 587.33, .89, .65);
                Chime(mix, .36, 783.99, .82, .58);
                break;
        }
        return mix.Pcm(cue == Cue.Step ? .08 : .17, .18f);
    }

    private static void Chain(Mix mix, double at, double strength)
    {
        for (int i = 0; i < 6; i++)
        {
            double onset = at + i * (.108 - i * .006);
            mix.Air(onset, .082, 1400, 7400, strength * 2);
            Chime(mix, onset, 1019 + i * 87, .21, strength);
        }
    }

    private static void Embers(Mix mix, double at, double length, double strength)
    {
        var scatter = new Random(85);
        for (int i = 0; i < 32; i++)
            mix.Air(at + scatter.NextDouble() * length, .02 + scatter.NextDouble() * .05, 480, 4300, strength);
    }
}

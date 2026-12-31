using BossOfTheDungeons.Desktop.Rendering;

namespace BossOfTheDungeons.Desktop.Audio;

internal static partial class Score
{
    private enum Voice { Lute, Flute, Chime }

    // One bass degree per bar. Four short phrases answer each other above
    // the changing roots. Degrees are relative to the regional mode.
    private sealed record Theme(double Root, int Tempo, Voice Lead, int[] Mode, int[] Bass, int[] Phrases)
    {
        public double Pitch(int degree) => Root * Math.Pow(2, degree / 7 + Mode[degree % 7] / 12d);
    }

    private static Theme For(Region region) => region switch
    {
        Region.Gates => new(73.42, 87, Voice.Lute, [0, 2, 3, 5, 7, 8, 10],
            [0, 5, 2, 4, 0, 3, 1, 4], [4, 2, 3, 0, 2, 0, 4, 5, 7, 6, 4, 2, 1, 4, 3, 2]),
        Region.Bridges => new(92.50, 93, Voice.Flute, [0, 1, 3, 5, 7, 8, 10],
            [0, 1, 0, 3, 5, 1, 4, 0], [2, 4, 1, 0, 4, 7, 6, 2, 7, 5, 2, 4, 2, 1, 0, 4]),
        Region.Mines => new(65.41, 106, Voice.Lute, [0, 1, 3, 5, 7, 8, 11],
            [0, 0, 3, 1, 5, 4, 1, 0], [0, 4, 4, 2, 1, 0, 3, 4, 4, 2, 1, 0, 7, 2, 1, 0]),
        Region.Cathedral => new(58.27, 76, Voice.Chime, [0, 2, 3, 5, 7, 9, 10],
            [0, 3, 6, 2, 5, 3, 4, 0], [0, 2, 4, 7, 6, 4, 2, 1, 4, 5, 7, 9, 7, 5, 4, 0]),
        Region.Crypt => new(82.41, 75, Voice.Flute, [0, 2, 3, 6, 7, 8, 11],
            [0, 5, 4, 0, 2, 3, 5, 4], [4, 3, 2, 1, 0, 4, 7, 6, 5, 4, 6, 2, 2, 0, 1, 4]),
        Region.Eclipse => new(61.74, 109, Voice.Chime, [0, 1, 4, 5, 7, 8, 10],
            [0, 4, 1, 0, 5, 2, 1, 4], [2, 1, 4, 0, 4, 6, 7, 3, 7, 6, 2, 5, 4, 2, 0, 2]),
        Region.Atlas => new(87.31, 90, Voice.Flute, [0, 2, 4, 6, 7, 9, 11],
            [0, 2, 5, 1, 4, 6, 1, 0], [4, 7, 3, 2, 0, 2, 5, 4, 7, 9, 4, 5, 2, 1, 4, 0]),
        Region.Trial => new(69.30, 114, Voice.Lute, [0, 2, 3, 5, 7, 8, 11],
            [0, 4, 5, 4, 2, 1, 3, 4], [0, 4, 7, 1, 2, 1, 2, 4, 4, 5, 7, 6, 0, 3, 4, 2]),
        Region.Flooded => new(77.78, 80, Voice.Chime, [0, 2, 3, 5, 7, 8, 10],
            [0, 6, 3, 4, 5, 2, 3, 0], [7, 4, 2, 0, 0, 4, 1, 2, 4, 2, 5, 7, 2, 1, 4, 0]),
        _ => throw new ArgumentOutOfRangeException(nameof(region))
    };

    public static byte[] Music(Region region, bool camp, bool boss)
    {
        var theme = For(region);
        double beat = 60 / (theme.Tempo * (camp ? .82 : boss ? 1.18 : 1));
        var mix = new Mix(32 * beat, 40 + (int)region);
        for (int bar = 0; bar < 8; bar++)
        {
            double at = bar * 4 * beat;
            int root = theme.Bass[bar];
            double bass = theme.Pitch(root);
            // Bowed low strings, very slightly out of tune with the stopped pipe.
            mix.Tone(at, 4.7 * beat, bass, .58, 1.4, .11);
            mix.Tone(at, 4.6 * beat, bass * 2.008, .29, 1.8, .26);
            mix.Tone(at, 4.4 * beat, theme.Pitch(root + 4), .31, 1.9, .35);
            mix.Tone(at, 4.3 * beat, theme.Pitch(root + 9), .22, 1.4, .44);
            if (!camp)
            {
                Drum(mix, at, .86);
                Drum(mix, at + (bar % 2 == 0 ? 2.5 : 2) * beat, .48);
                if (boss)
                {
                    Drum(mix, at + 1.5 * beat, .55);
                    Drum(mix, at + 3.5 * beat, .66);
                    for (int i = 0; i < 8; i++)
                        Pluck(mix, at + beat * i / 2, theme.Pitch(root + (i % 3 == 2 ? 11 : 7)), .36 * beat, .38);
                }
            }

            // The camp leaves space after each phrase. During the second
            // four bars an echo in a lower register answers the lead.
            int phrase = (bar + bar / 4) % 4;
            ReadOnlySpan<double> rhythm = bar % 2 == 0 ? [.125, 1, 1.5, 3] : [.5, 1.5, 2.5, 3.25];
            for (int note = 0; note < 4; note++)
            {
                if (camp && (note == 1 || note == 3 && bar % 2 == 1)) continue;
                int degree = root + 14 + theme.Phrases[phrase * 4 + note];
                if (degree >= 24) degree -= 7;
                double onset = at + rhythm[note] * beat;
                double pitch = theme.Pitch(degree);
                double strength = note is 0 or 2 ? .78 : .49;
                if (theme.Lead == Voice.Flute)
                {
                    mix.Tone(onset, beat, pitch, strength * .57, 2.2, .08);
                    mix.Tone(onset, beat, pitch * 1.006, strength * .32, 1.9, .12);
                    mix.Tone(onset, beat * .8, pitch * 3, strength * .08, 3, .04);
                    mix.Air(onset, .24, 800, 3600, .13);
                }
                else if (theme.Lead == Voice.Chime)
                    Chime(mix, onset, pitch, beat * 2.8, strength * .75);
                else Pluck(mix, onset, pitch, 1.6 * beat, strength);
                if (bar >= 4 && note % 2 == 0)
                    Pluck(mix, onset + beat * .75, pitch / 2, 1.5 * beat, .33);
            }
        }
        return mix.Pcm(.125, .24f);
    }

    private static void Drum(Mix mix, double at, double strength)
    {
        mix.Sweep(at, .32, 123, 39, strength);
        mix.Tone(at, .38, 95, strength * .31);
        mix.Air(at, .12, 350, 2500, strength * .56);
    }

    private static void Pluck(Mix mix, double at, double hz, double duration, double strength)
    {
        mix.Tone(at, duration, hz, strength);
        mix.Tone(at, duration * .7, hz * 2.002, strength * .33);
        mix.Tone(at, duration * .31, hz * 3.01, strength * .29);
        mix.Air(at, .032, 1200, 5000, strength * .41);
    }

    private static void Chime(Mix mix, double at, double hz, double duration, double strength)
    {
        mix.Tone(at, duration, hz, strength, 4);
        mix.Tone(at, duration, hz * 1.007, strength * .38, 3);
        mix.Tone(at, duration * .72, hz * 2.39, strength * .4);
        mix.Tone(at, duration * .43, hz * 3.98, strength * .21);
    }
}

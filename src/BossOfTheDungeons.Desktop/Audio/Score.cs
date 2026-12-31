using System.Buffers.Binary;

namespace BossOfTheDungeons.Desktop.Audio;

// PCM is rendered off the game clock. A mix owns its noise source and never
// touches a game seed, the audio device or the previous region's buffers.
internal static partial class Score
{
    public const int Rate = 22050;

    private sealed class Mix(double seconds, int seed, bool loop = true)
    {
        private readonly float[] _samples = new float[(int)Math.Round(seconds * Rate)];
        private readonly Random _noise = new(seed);

        // Write the tail of a note across the loop point so long notes and room
        // reflections from the last bar are already audible in the first.
        private void Add(double start, int index, float value)
        {
            int position = (int)(start * Rate) + index;
            if (position < _samples.Length) _samples[position] += value;
            else if (loop) _samples[position - _samples.Length] += value;
        }

        // Two delayed samples generate a damped sinusoid. Only the initial
        // coefficients require trigonometry, even for sustained strings.
        public void Tone(double at, double length, double hz, double gain, double decay = 5, double attack = .003)
        {
            int count = (int)(length * Rate);
            double angle = Math.Tau * hz / Rate;
            double radius = Math.Exp(-decay / count);
            double feedback = 2 * radius * Math.Cos(angle);
            double loss = radius * radius;
            double previous = 0, current = gain * Math.Sin(angle);
            double rise = attack * Rate, release = Math.Min(.15 * Rate, .28 * count);
            for (int i = 0; i < count; i++)
            {
                double envelope = Math.Min(1, Math.Min(i / rise, (count - i) / release));
                Add(at, i, (float)(current * envelope));
                (previous, current) = (current, feedback * current - loss * previous);
            }
        }

        public void Sweep(double at, double length, double from, double to, double gain)
        {
            int count = (int)(length * Rate);
            double phase = 0, step = Math.Tau * from / Rate;
            double change = Math.Pow(to / from, 1d / count);
            for (int i = 0; i < count; i++)
            {
                double remaining = 1 - (double)i / count;
                Add(at, i, (float)(Math.Sin(phase) * gain * remaining * remaining * Math.Min(1, i / 55d)));
                phase += step;
                step *= change;
            }
        }

        // Difference of two low passes, from wind to the rasp of metal.
        public void Air(double at, double length, double low, double high, double gain, double attack = .02)
        {
            double a = 1 - Math.Exp(-Math.Tau * low / Rate);
            double b = 1 - Math.Exp(-Math.Tau * high / Rate);
            double slow = 0, fast = 0;
            int count = (int)(length * Rate);
            for (int i = 0; i < count; i++)
            {
                double noise = _noise.NextDouble() * 2 - 1;
                slow += (noise - slow) * a;
                fast += (noise - fast) * b;
                double x = i / (double)count;
                double envelope = Math.Min(1, x / attack) * (1 - x) * (1 - x);
                Add(at, i, (float)((fast - slow) * gain * envelope));
            }
        }

        public byte[] Pcm(double level, float room)
        {
            int count = _samples.Length;
            double energy = 0;
            foreach (float sample in _samples) energy += sample * sample;
            double scale = level / Math.Sqrt(Math.Max(1e-10, energy / count));
            byte[] pcm = new byte[count * 2];
            float Echo(int i) => i >= 0 ? _samples[i] : loop ? _samples[i + count] : 0;
            for (int i = 0; i < count; i++)
            {
                double reflections = Echo(i - 1087) - .56 * Echo(i - 1861) + .43 * Echo(i - 3271);
                double signal = scale * (_samples[i] + room * reflections);
                // Keep transient headroom and de-click both edges.
                double peak = Math.Abs(signal);
                if (peak > .6) signal = Math.CopySign(.6 + .3 * (peak - .6) / (peak - .3), signal);
                double taper = Math.Min(1, Math.Min(i, count - i - 1) / 48d);
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2), (short)(signal * taper * short.MaxValue));
            }
            return pcm;
        }
    }
}

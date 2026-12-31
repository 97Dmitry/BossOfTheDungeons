using System.Buffers.Binary;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Rendering;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class ScoreTests
{
    [Fact]
    public void EveryRegionHasDistinctSeamlessCampBattleBossAndEnvironmentLoops()
    {
        var fingerprints = new HashSet<int>();
        foreach (var region in Enum.GetValues<Region>())
        {
            foreach (var (camp, boss) in new[] { (true, false), (false, false), (false, true) })
            {
                var theme = Score.Music(region, camp, boss);
                Assert.True(fingerprints.Add(CheckPcm(theme, 12, 36, AudioMixer.MusicGain, .28)));
            }
            Assert.True(fingerprints.Add(CheckPcm(Score.Ambience(region), 8, 24, AudioMixer.AmbienceGain, .23)));
        }
    }

    [Fact]
    public void EveryCueIsAudibleAndTheFallenHeroHasALongerBellThanAnEnemy()
    {
        var fingerprints = new HashSet<int>();
        foreach (var cue in Enum.GetValues<Cue>())
            Assert.True(fingerprints.Add(CheckPcm(Score.Effect(cue), .08, 4, AudioMixer.EffectsGain, .44)));
        Assert.True(Score.Effect(Cue.Bell).Length > Score.Effect(Cue.Death).Length);
    }

    [Fact]
    public void RenderingOtherScenesNeverAdvancesTheSameScoreOrChangesAnEarlierBuffer()
    {
        var gate = Score.Ambience(Region.Gates);
        var copy = gate.ToArray();
        _ = Score.Effect(Cue.Phase);
        _ = Score.Ambience(Region.Flooded);
        Assert.True(copy.AsSpan().SequenceEqual(gate));
        Assert.True(copy.AsSpan().SequenceEqual(Score.Ambience(Region.Gates)));
    }

    private static int CheckPcm(byte[] pcm, double minSeconds, double maxSeconds, double gain, double ceiling)
    {
        Assert.Equal(0, pcm.Length % 2);
        Assert.InRange(pcm.Length / (2d * Score.Rate), minSeconds, maxSeconds);
        Assert.Equal(0, BinaryPrimitives.ReadInt16LittleEndian(pcm));
        Assert.Equal(0, BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(pcm.Length - 2)));
        long energy = 0;
        int peak = 0;
        for (int i = 0; i < pcm.Length; i += 2)
        {
            int value = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i));
            energy += value * value;
            peak = Math.Max(peak, Math.Abs(value));
        }
        Assert.InRange(Math.Sqrt(energy * 2d / pcm.Length) / short.MaxValue, .025, .24);
        Assert.InRange(peak, 2000, 31500);
        // Even with all three sliders at 100%, their peaks sum to at most 95%.
        Assert.InRange(peak * gain / short.MaxValue, 0, ceiling);
        var hash = new HashCode();
        hash.AddBytes(pcm);
        return hash.ToHashCode();
    }
}

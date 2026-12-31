using BossOfTheDungeons.Application.Preferences;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework.Audio;

namespace BossOfTheDungeons.Desktop.Audio;

internal readonly record struct Soundscape(Region Region, bool Camp, bool Boss);

// All OpenAL calls stay on the game thread. A change of region can overtake
// synthesis, so a completed buffer is installed only for the requested scene.
internal sealed class AudioMixer : IDisposable
{
    internal const float MusicGain = .38f, AmbienceGain = .35f, EffectsGain = .53f;
    private readonly Loop<Soundscape> _music;
    private readonly Loop<Region> _ambience;
    private readonly Dictionary<Cue, SoundEffect> _bank = [];
    private readonly List<SoundEffectInstance> _voices = [];
    private readonly Func<byte[], SoundEffect> _create;
    private float _gain;
    public bool Available { get; private set; } = true;
    internal bool Ready => _music.Playing && _ambience.Playing;

    public AudioMixer(Func<byte[], SoundEffect>? create = null)
    {
        _create = create ?? (bytes => new SoundEffect(bytes, Score.Rate, AudioChannels.Mono));
        _music = new(_create, scene => Score.Music(scene.Region, scene.Camp, scene.Boss));
        _ambience = new(_create, Score.Ambience);
    }

    public void Update(Soundscape scene, FeedbackOptions levels, float delta)
    {
        if (!Available) return;
        try
        {
            _gain = levels.Muted ? 0 : levels.Effects * EffectsGain / 100;
            for (int i = _voices.Count - 1; i >= 0; i--)
            {
                var voice = _voices[i];
                if (_gain == 0 || voice.State == SoundState.Stopped)
                {
                    voice.Dispose();
                    _voices.RemoveAt(i);
                }
            }
            BalanceVoices();
            _music.Update(scene, levels.Muted ? 0 : levels.Music * MusicGain / 100, delta);
            _ambience.Update(scene.Region, levels.Muted ? 0 : levels.Ambience * AmbienceGain / 100, delta);
        }
        catch (Exception ex) when (DeviceFailure(ex)) { Dispose(); }
    }

    public void Play(Cue cue)
    {
        if (!Available || _gain == 0) return;
        try
        {
            if (!_bank.TryGetValue(cue, out var sound))
                _bank[cue] = sound = _create(Score.Effect(cue));
            if (_voices.Count >= 12)
            {
                _voices[0].Dispose();
                _voices.RemoveAt(0);
            }
            var voice = sound.CreateInstance();
            _voices.Add(voice);
            BalanceVoices();
            voice.Play();
        }
        catch (InstancePlayLimitException) { /* Drop this accent without stopping the score. */ }
        catch (Exception ex) when (DeviceFailure(ex)) { Dispose(); }
    }

    // At full scale the measured music, ambience and shared effect peaks stay
    // below .28 + .23 + .44. Rebalance before starting a simultaneous impact.
    private void BalanceVoices()
    {
        float volume = _gain / Math.Max(1, _voices.Count);
        foreach (var voice in _voices)
            if (voice.Volume != volume) voice.Volume = volume;
    }

    private static bool DeviceFailure(Exception e) => e is NoAudioHardwareException or DllNotFoundException
        or EntryPointNotFoundException or TypeInitializationException or InvalidOperationException or PlatformNotSupportedException;

    public void Dispose()
    {
        if (!Available) return;
        Available = false;
        _music.Dispose();
        _ambience.Dispose();
        foreach (var voice in _voices) voice.Dispose();
        _voices.Clear();
        foreach (var sound in _bank.Values) sound.Dispose();
        _bank.Clear();
    }

    private sealed class Loop<T>(Func<byte[], SoundEffect> create, Func<T, byte[]> render) : IDisposable where T : struct
    {
        private T _current, _loading;
        private Task<byte[]>? _pending;
        private SoundEffect? _sound;
        private SoundEffectInstance? _player;
        private float _fade;
        public bool Playing => _player != null;

        public void Update(T request, float gain, float delta)
        {
            bool change = _player == null || !EqualityComparer<T>.Default.Equals(_current, request);
            if (_player != null)
            {
                _fade = Math.Clamp(_fade + delta * (change ? -3 : 2), 0, 1);
                float volume = gain * _fade;
                if (_player.Volume != volume) _player.Volume = volume;
                if (_fade == 0 || gain == 0) Release();
            }

            // At most one synthesis job per bus. Don't retain a stale task's PCM.
            if (_pending is { IsCompleted: true } && (gain == 0 || !EqualityComparer<T>.Default.Equals(_loading, request)))
                _pending = null;
            if (gain == 0 || !change) return;
            if (_pending == null)
            {
                _loading = request;
                _pending = Start(request);
            }
            if (_player != null || !_pending.IsCompleted) return;
            var samples = _pending.GetAwaiter().GetResult();
            _pending = null;
            _sound = create(samples);
            _player = _sound.CreateInstance();
            _player.IsLooped = true;
            _player.Volume = 0;
            _player.Play();
            _current = request;
        }

        private Task<byte[]> Start(T request) => Task.Run(() => render(request));

        private void Release()
        {
            _player?.Dispose();
            _sound?.Dispose();
            _player = null;
            _sound = null;
            _fade = 0;
        }

        public void Dispose()
        {
            Release();
            _pending = null;
        }
    }
}

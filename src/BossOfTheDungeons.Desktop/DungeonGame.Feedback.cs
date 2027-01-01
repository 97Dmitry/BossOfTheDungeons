using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Application.Preferences;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Settings;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class DungeonGame
{
    private readonly AudioMixer _audio = new();
    private readonly FeedbackTrack _feedback;
    private readonly IFeedbackStore _preferences;
    private readonly SettingsPanel _settings;
    private FeedbackOptions _saved;
    private bool _muteChanged;

    private bool SettingsInput(KeyboardState keys, MouseState mouse, GamePadState pad)
    {
        bool wasOpen = _settings.Open;
        bool muted = _settings.Options.Muted;
        bool home = _client.Solo == null && _client.Network == null && _client.Browser == null &&
            _client.Page.Title == "Собор безымянных";
        bool consumed = _settings.Read(Bounds, keys, mouse, pad, IsActive, home);
        _muteChanged |= muted != _settings.Options.Muted;
        if (wasOpen && !_settings.Open) PersistOptions();
        return consumed;
    }

    private void PersistOptions()
    {
        var next = _settings.Options;
        if (_launch.Mute && !_muteChanged) next = next with { Muted = _saved.Muted };
        _settings.SaveFailed = next != _saved && !_preferences.TrySave(next);
        if (!_settings.SaveFailed) _saved = next;
    }

    private void Walk(Journey game, Vector2 direction, float delta)
    {
        // Match alternating foot plants in CampPainter instead of frame count.
        int Plant() => (int)(game.Courtyard.Distance * .07f / MathF.PI);
        int before = Plant();
        game.AdvanceCamp(direction, delta, _client.Still);
        if (game.Courtyard.Moving && Plant() > before) _audio.Play(Cue.Step);
    }

    private Soundscape Scene()
    {
        var local = _client.Solo?.PartyPractice?.View;
        var party = _client.Network?.FeedbackRoom?.Battle ?? local?.Battle ?? local?.FinalBattle ?? _room.Ending;
        var run = _client.Solo?.Run;
        var editor = _client.Browser;
        var room = _battle.Room ?? _client.Solo?.Practice?.Battle.Room ?? _client.Solo?.RecordedRoom ??
            run?.Battle?.Room ?? editor?.Orders?.Battle.Room;
        var region = party != null ? Scenery.At(party.Depth, party.Atlas, party.Trial) :
            Scenery.At(room, run, editor?.Designer?.Depth ?? editor?.Current.Depth);
        if (room?.Route == Route.Secret || _client.Network?.FeedbackRoom?.Mod == null &&
            party?.Enemies is [{ Kind: EnemyKind.Tollkeeper }])
            region = Region.Flooded;
        bool boss = party != null ? Array.Exists(party.Enemies, e => Bestiary.Get(e.Kind).Boss) :
            room?.Enemies.Any(e => e.Boss) == true;
        return new(region, room == null && party == null, boss);
    }
}

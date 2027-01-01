using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Settings;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Infrastructure.Persistence;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class DungeonGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly GameClient _client;
    private readonly Launch _launch;
    private readonly Controls _controls = new();
    private SpriteBatch _batch = null!;
    private Illustrations _art = null!;
    private Canvas _canvas = null!;
    private RenderTarget2D _scene = null!;
    private MenuPainter _menu = null!;
    private CampPainter _camp = null!;
    private HallPainter _halls = null!;
    private DesignerPainter _designer = null!;
    private ActorRig _actors = null!;
    private BattlePainter _battle = null!;
    private Scenery _scenery = null!;
    private RoomPainter _room = null!;
    private bool _captured;

    public DungeonGame(GameClient client, Launch launch, IFeedbackStore? preferences = null)
    {
        _client = client;
        _launch = launch;
        _preferences = preferences ?? new FeedbackStore();
        _saved = launch.Capture != null ? new() : _preferences.Load();
        _settings = new(launch.Mute ? _saved with { Muted = true } : _saved);
        _feedback = new(_audio.Play);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720
        };
        Window.Title = "Собор безымянных";
        Window.AllowUserResizing = true;
        Window.TextInput += (_, e) =>
        {
            var state = Keyboard.GetState();
            if (IsActive && !_settings.Open && _client.Browser?.ClosePending != true &&
                !state.IsKeyDown(Keys.LeftControl) && !state.IsKeyDown(Keys.RightControl))
                _controls.Type(e.Character);
        };
        _controls.BeginInput(_client);
        IsMouseVisible = true;
        Exiting += (_, args) =>
        {
            if (_client.Browser?.ConfirmClose() == false) args.Cancel = true;
        };
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _scene = new RenderTarget2D(GraphicsDevice, Stage.Width, Stage.Height);
        _art = new Illustrations(GraphicsDevice);
        _canvas = new Canvas(_batch, _art, _controls);
        _actors = new ActorRig(_batch, _art);
        _battle = new BattlePainter(_batch, _art, _canvas, _actors);
        _menu = new MenuPainter(_battle, _canvas);
        _camp = new CampPainter(_batch, _art, _canvas, _actors);
        _halls = new HallPainter(_battle, _canvas);
        _designer = new DesignerPainter(_battle, _canvas, _controls);
        _scenery = new Scenery(_batch, _art, _canvas);
        _room = new RoomPainter(_battle, _canvas);
    }

    private Rectangle Bounds => Stage.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth,
        GraphicsDevice.PresentationParameters.BackBufferHeight);

    protected override void Update(GameTime time)
    {
        if (_launch.Capture == null)
        {
            float delta = (float)time.ElapsedGameTime.TotalSeconds;
            var mouse = Mouse.GetState();
            var run = _client.Solo?.Run;
            var practice = _client.Solo?.Practice;
            int actions = practice?.Count ?? 0;
            var workshop = _client.Browser?.Run;
            var hall = workshop?.Current;
            var previousScreen = _client.Solo?.Screen;
            var before = run?.Battle;
            var last = run?.LastAction ?? workshop?.LastAction;
            int visits = run?.Encounters.Count ?? 0;
            var cursor = Stage.Map(Bounds, mouse.Position);
            _scenery.Track(cursor?.X ?? Stage.Width / 2, delta, _client.Still);
            var keys = Keyboard.GetState();
            var pad = GamePad.GetState(PlayerIndex.One, GamePadDeadZone.Circular);
            bool closing = _client.Browser?.ClosePending == true;
            bool consumed = !closing && SettingsInput(keys, mouse, pad);
            var playback = _controls.Read(_client, Bounds, keys, mouse, IsActive && !consumed, pad,
                _battle.Playing || _room.Ending != null || _room.Bracing || _room.Entrance != null);
            if (previousScreen is Screen.Log or Screen.Review && previousScreen != _client.Solo?.Screen)
                _feedback.Reset();
            if (IsActive && !consumed && !_battle.Playing && _client.Solo is { Screen: Screen.Camp } camp)
                Walk(camp, Controls.Direction(keys, pad), delta);
            // Room updates remain live under the overlay. Solo cutscenes pause.
            float elapsed = closing || _settings.Open && _client.Network == null ? 0 : delta;
            // A guardian may already have attacked on entry. Its hit cues and
            // opening action must start together after the reveal.
            if (_battle.Entrance == null && _room.Entrance == null) _feedback.Advance(elapsed);
            _battle.Advance(elapsed);
            if (playback == Playback.Skip)
            {
                _battle.Skip();
                _room.Skip();
                _feedback.Skip();
            }
            else if (playback == Playback.Replay && _client.Solo is { ReviewHero: { } actor } review)
                _battle.Play(review.Choices[review.Selected].Replay!, actor.Class, _feedback);
            if (practice != null)
            {
                if (!ReferenceEquals(practice, _client.Solo?.Practice) || practice.Count < actions)
                    _feedback.Reset();
                else if (practice.Count > actions && practice.LastAction is { } played)
                    _battle.Play(played, practice.Hero.Class, _feedback, _client.Still);
            }
            else if (run != null && ReferenceEquals(run, _client.Solo?.Run))
            {
                if (before != null && run.LastAction is { } turn && !ReferenceEquals(last, turn))
                    _battle.Play(turn, run.Hero.Class, _feedback, _client.Still);
                else if (before == null && run.Encounters.Count > visits)
                {
                    var opened = run.Battle ?? new BattleReview(run, run.Encounters[^1]).Opening;
                    _feedback.Reset();
                    _audio.Play(Cue.Gate);
                    _battle.PlayOpening(opened, run.Hero.Class, _feedback, _client.Still);
                }
            }
            else if (run != null) _feedback.Reset();
            if (_client.Browser?.Run is { } test)
            {
                if (hall != test.Current)
                {
                    _feedback.Reset();
                    _audio.Play(Cue.Gate);
                    _battle.PlayOpening(test.Battle, test.Hero.Class, _feedback, _client.Still);
                }
                else if (test.LastAction is { } played && !ReferenceEquals(last, played))
                    _battle.Play(played, test.Hero.Class, _feedback, _client.Still);
            }
            else if (workshop != null) _feedback.Reset();
            _client.Poll();
            _room.Update(_client.Network?.FeedbackRoom ?? _client.Solo?.PartyPractice?.View, elapsed, _client.Still, _feedback);
            _audio.Update(Scene(), _settings.Options, delta);
            _controls.BeginInput(_client);
            if (_client.Exiting) Exit();
        }
        base.Update(time);
    }

    protected override void Draw(GameTime time)
    {
        var game = _client.Solo;
        var net = _client.Network;
        var view = net?.Room ?? game?.PartyPractice?.View;
        var party = view == null || game?.ReadingPartyNotes == true ? null : view.Battle ?? _room.Ending;
        var editor = _client.Browser;
        bool battle = _battle.Playing || game?.Screen == Screen.Battle || editor?.Orders != null;
        var entrance = _battle.Entrance ?? _room.Entrance;
        bool still = _client.Still;
        float seconds = still ? 0 : (float)time.TotalGameTime.TotalSeconds;
        var options = _settings.Options;
        int shake = !still && options.Shake && (battle || party != null) ? _feedback.Shake : 0;
        _actors.CameraOffset = shake;
        _actors.ReduceFlashes = _canvas.ReduceFlashes = options.ReduceFlashes;
        GraphicsDevice.SetRenderTarget(_scene);
        GraphicsDevice.Clear(Canvas.Ink);
        _batch.Begin(samplerState: SamplerState.LinearClamp);
        bool walking = !battle && game is { Screen: Screen.Camp, Courtyard.MapOpen: false };
        if (!walking)
            _scenery.Draw(Scene().Region, entrance?.BackdropHeight ??
                (battle ? BattlePainter.Height : editor?.Designer != null ? DesignerLayout.SceneHeight :
                    editor != null ? HallPainter.Height :
                    party != null ? RoomPainter.Height : Stage.Height), seconds, still, shake);
        if (_battle.Playing) _battle.DrawMotion(seconds, editor?.EncounterTitle, game?.Practice != null);
        else if (editor?.Orders != null) _battle.Draw(editor, seconds, still);
        else if (editor?.Designer is { } designer) _designer.Draw(designer, seconds, still);
        else if (editor != null) _halls.Draw(editor, seconds, still);
        else if (battle) _battle.Draw(game!, seconds, still);
        else if (game?.Screen == Screen.PracticeResult) _battle.DrawPracticeResult(game, seconds, still);
        else if (walking) _camp.Draw(game!, seconds, still, _client.WatchStatus);
        else if (party != null) _room.Draw(_client, view!, party, seconds, still);
        else if (game?.PartyPractice != null) _room.DrawReport(game);
        else if (game != null) _menu.Draw(game, seconds, still, _client.WatchStatus, _controls.DragPosition);
        else _menu.Landing(_client, _controls, seconds);
        if (entrance == null && options.Captions && _feedback.Caption is { } caption &&
            (battle || party != null || net?.Room?.FinalBattle != null ||
             game?.Screen is Screen.Loot or Screen.Defeat or Screen.Victory or Screen.Crowned or Screen.Completed))
            CaptionPainter.Draw(_canvas, caption, party != null, battle, _battle.Playing);
        if (!walking && entrance == null && (net?.Notice ?? game?.Notice ?? _client.Notice) is { } notice)
        {
            int width = battle ? BattlePainter.Inspect.Left - 8 :
                party != null ? RoomPainter.Back.Left - 8 : Stage.Adjust.Left - 8;
            _canvas.Fill(0, 750, width, 60, Canvas.Ink);
            _canvas.Paragraph(notice, 25, 751, width - 40, 22, Canvas.Coral, maxHeight: 55);
        }
        _settings.Draw(_canvas, _audio.Available);
        if (editor?.ClosePending == true) _designer.ConfirmClose();
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(samplerState: SamplerState.LinearClamp);
        _batch.Draw(_scene, Bounds, Color.White);
        _batch.End();
        if (!_captured && _launch.Capture is { } file)
        {
            using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
            _scene.SaveAsPng(output, Stage.Width, Stage.Height);
            _captured = true;
            Exit();
        }
        base.Draw(time);
    }

    protected override void UnloadContent()
    {
        if (_settings.Open) PersistOptions();
        _audio.Dispose();
        _actors?.Dispose();
        _scene?.Dispose();
        _art?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }
}

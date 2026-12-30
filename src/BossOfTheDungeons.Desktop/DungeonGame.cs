using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed class DungeonGame : Game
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
    private ActorRig _actors = null!;
    private BattlePainter _battle = null!;
    private Scenery _scenery = null!;
    private RoomPainter _room = null!;
    private bool _captured;

    public DungeonGame(GameClient client, Launch launch)
    {
        _client = client;
        _launch = launch;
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
            if (IsActive && !state.IsKeyDown(Keys.LeftControl) && !state.IsKeyDown(Keys.RightControl))
                _controls.Type(e.Character);
        };
        _controls.BeginInput(_client);
        IsMouseVisible = true;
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
            var before = run?.Battle;
            var last = run?.LastAction;
            var cursor = Stage.Map(Bounds, mouse.Position);
            _scenery.Track(cursor?.X ?? Stage.Width / 2, delta, _client.Still);
            var keys = Keyboard.GetState();
            var pad = GamePad.GetState(PlayerIndex.One, GamePadDeadZone.Circular);
            var playback = _controls.Read(_client, Bounds, keys, mouse, IsActive, pad, _battle.Playing || _room.Ending != null);
            if (IsActive && !_battle.Playing && _client.Solo is { Screen: Screen.Camp } camp)
                camp.AdvanceCamp(Controls.Direction(keys, pad), delta, _client.Still);
            if (playback == Playback.Skip)
            {
                _battle.Skip();
                _room.Skip();
            }
            else if (playback == Playback.Replay && _client.Solo is { } review)
                _battle.Play(review.Choices[review.Selected].Replay!, (review.ReviewHero ?? review.Run!.Hero).Class);
            _battle.Advance(delta);
            if (!_client.Still && run != null && ReferenceEquals(run, _client.Solo?.Run))
            {
                if (before != null && run.LastAction is { } turn && !ReferenceEquals(last, turn))
                    _battle.Play(turn, run.Hero.Class);
                else if (before == null && run.Battle is { } opened)
                    _battle.PlayOpening(opened, run.Hero.Class);
            }
            _client.Poll();
            _room.Update(_client.Network?.Room, delta, _client.Still);
            _controls.BeginInput(_client);
            if (_client.Exiting) Exit();
        }
        base.Update(time);
    }

    protected override void Draw(GameTime time)
    {
        var game = _client.Solo;
        var net = _client.Network;
        var party = net?.Room?.Battle ?? _room.Ending;
        var room = _battle.Room ?? game?.Run?.Battle?.Room;
        bool battle = _battle.Playing || game?.Screen == Screen.Battle;
        bool still = _client.Still;
        float seconds = still ? 0 : (float)time.TotalGameTime.TotalSeconds;
        var region = Scenery.At(party?.Depth ?? room?.Depth ?? game?.Run?.DisplayDepth ?? 1,
            party?.Atlas ?? (room?.Visit != null || game?.Run?.Atlas != null),
            party?.Trial ?? room?.Visit?.Trial ?? false);
        if (room?.Route == Route.Secret || party?.Enemies is [{ Kind: EnemyKind.Tollkeeper }])
            region = Region.Flooded;
        GraphicsDevice.SetRenderTarget(_scene);
        GraphicsDevice.Clear(Canvas.Ink);
        _batch.Begin(samplerState: SamplerState.LinearClamp);
        bool walking = !battle && game is { Screen: Screen.Camp, Courtyard.MapOpen: false };
        if (!walking)
            _scenery.Draw(region, battle ? 614 : party != null ? RoomPainter.Height : Stage.Height, seconds, still);
        if (_battle.Playing) _battle.DrawMotion(seconds);
        else if (battle) _battle.Draw(game!, seconds, still);
        else if (walking) _camp.Draw(game!, seconds, still, _client.WatchStatus);
        else if (game != null) _menu.Draw(game, seconds, still, _client.WatchStatus, _controls.DragPosition);
        else if (party != null) _room.Draw(net!, party, seconds, still);
        else _menu.Landing(_client, _controls, seconds);
        if (!walking && (net?.Notice ?? game?.Notice ?? _client.Notice) is { } notice)
        {
            int width = battle ? BattlePainter.Inspect.Left - 8 :
                party != null ? RoomPainter.Back.Left - 8 : Stage.Adjust.Left - 8;
            _canvas.Fill(0, 750, width, 60, Canvas.Ink);
            _canvas.Paragraph(notice, 25, 751, width - 40, 22, Canvas.Coral, maxHeight: 55);
        }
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
        _actors?.Dispose();
        _scene?.Dispose();
        _art?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }
}

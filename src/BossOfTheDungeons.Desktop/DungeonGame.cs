using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed class DungeonGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly Journey _game;
    private readonly Launch _launch;
    private readonly Controls _controls = new();
    private SpriteBatch _batch = null!;
    private Illustrations _art = null!;
    private Canvas _canvas = null!;
    private RenderTarget2D _scene = null!;
    private MenuPainter _menu = null!;
    private BattlePainter _battle = null!;
    private float _impact = 1;
    private bool _captured;

    public DungeonGame(Journey game, Launch launch)
    {
        _game = game;
        _launch = launch;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720
        };
        Window.Title = "Собор безымянных   ·   Ржавые врата";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _scene = new RenderTarget2D(GraphicsDevice, Stage.Width, Stage.Height);
        _art = new Illustrations(GraphicsDevice);
        _canvas = new Canvas(_batch, _art);
        _menu = new MenuPainter(_batch, _art, _canvas);
        _battle = new BattlePainter(_batch, _art, _canvas);
    }

    private Rectangle Bounds => Stage.Fit(GraphicsDevice.PresentationParameters.BackBufferWidth,
        GraphicsDevice.PresentationParameters.BackBufferHeight);

    protected override void Update(GameTime time)
    {
        if (_launch.Capture == null)
        {
            var last = _game.LastTurn;
            _controls.Read(_game, Bounds, Keyboard.GetState(), Mouse.GetState(), IsActive);
            if (!_launch.Still && _game.LastTurn != null && !ReferenceEquals(last, _game.LastTurn))
                _impact = 0;
            else _impact = Math.Min(1, _impact + (float)time.ElapsedGameTime.TotalSeconds / .60f);
            if (_game.Exiting) Exit();
        }
        base.Update(time);
    }

    protected override void Draw(GameTime time)
    {
        bool battle = _game.Screen == Screen.Battle;
        GraphicsDevice.SetRenderTarget(_scene);
        GraphicsDevice.Clear(Canvas.Ink);
        _batch.Begin(samplerState: SamplerState.LinearClamp);
        _batch.Draw(_art.Gate, new Rectangle(0, 0, Stage.Width, battle ? 614 : Stage.Height), Color.White);
        if (!_launch.Still) Embers((float)time.TotalGameTime.TotalSeconds);
        if (battle) _battle.Draw(_game, _impact);
        else _menu.Draw(_game);
        if (_game.Notice is { } notice)
        {
            _canvas.Fill(0, 750, Stage.Width, 60, Canvas.Ink);
            _canvas.Paragraph(notice, 35, 751, 1370, 22, Canvas.Coral, maxHeight: 55);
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

    private void Embers(float seconds)
    {
        for (int i = 0; i < 80; i++)
        {
            float age = (i * .318f + seconds * (.08f + .02f * (i % 6))) % 1;
            int x = (int)(i * 277 % Stage.Width + 22 * MathF.Sin(i + age * 5));
            int y = (int)(552 - 463 * age);
            Color color = Canvas.Gold * (.8f * MathF.Sin(MathF.PI * age));
            _canvas.Fill(x, y, 2, 3, color);
            _canvas.Light(x, y, 9, color * .65f);
        }
    }

    protected override void UnloadContent()
    {
        _scene?.Dispose();
        _art?.Dispose();
        _batch?.Dispose();
        base.UnloadContent();
    }
}

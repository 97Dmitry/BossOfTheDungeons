namespace BossOfTheDungeons.Presentation.Battles;

// The short clock belongs to the stage. Input, command positions and forecast
// stay live while a completed command and the enemies' answers play in order.
internal static partial class BattleImpact
{
    public const int FrameTime = 65;
    public const int Frames = 7;
    public const int Duration = Frames * FrameTime;

    public static int Frame(long elapsed) =>
        elapsed is >= 0 and < Duration ? 1 + (int)(elapsed / FrameTime) : 0;

    private enum Stroke
    {
        Slash, Cross, Hook, Thrust, Maul, Bow, Volley, Fire, Storm, Hex, Drain, Poison,
        Web, Bells, Frost, Claws, Fangs, Breath
    }

    private static Stroke HeroStroke(CharacterClassEnum hero, SkillId id) => id switch
    {
        SkillId.Basic => hero switch
        {
            CharacterClassEnum.Mage => Stroke.Fire,
            CharacterClassEnum.ShadowMage => Stroke.Hex,
            CharacterClassEnum.Ranger => Stroke.Bow,
            CharacterClassEnum.Rogue => Stroke.Hook,
            CharacterClassEnum.Thief => Stroke.Thrust,
            CharacterClassEnum.Shadow => Stroke.Cross,
            CharacterClassEnum.Paladin => Stroke.Maul,
            _ => Stroke.Slash
        },
        SkillId.FireBall or SkillId.Crucible or SkillId.Cauterize or SkillId.EmberWard => Stroke.Fire,
        SkillId.Storm or SkillId.Sparks => Stroke.Storm,
        SkillId.Pin or SkillId.Lance => Stroke.Bow,
        SkillId.Volley or SkillId.Needles => Stroke.Volley,
        SkillId.Drain or SkillId.Harvest => Stroke.Drain,
        SkillId.Plague or SkillId.DistillVenom => Stroke.Poison,
        SkillId.Web or SkillId.Fetters => Stroke.Web,
        SkillId.Overtone or SkillId.Vespers or SkillId.Requiem or SkillId.Sanctuary or SkillId.Shout => Stroke.Bells,
        SkillId.Hex or SkillId.Nightfall or SkillId.Smoke => Stroke.Hex,
        SkillId.HeavyAir or SkillId.Slow => Stroke.Frost,
        SkillId.Sunder or SkillId.Ram or SkillId.Smite or SkillId.Bulwark => Stroke.Maul,
        SkillId.Bloodletting or SkillId.DoubleStrike => Stroke.Cross,
        SkillId.Filch => Stroke.Thrust,
        SkillId.Hook => Stroke.Hook,
        _ => Stroke.Slash
    };

    private static Stroke EnemyStroke(EnemyKind kind, Move? move) => (kind, move) switch
    {
        (EnemyKind.Bear, _) => Stroke.Claws,
        (EnemyKind.Chimera, Move.Burn or Move.Flare) => Stroke.Breath,
        (EnemyKind.Widow, Move.Poison) => Stroke.Web,
        (EnemyKind.Hound or EnemyKind.Chimera or EnemyKind.Widow or EnemyKind.Viper, _) => Stroke.Fangs,
        (EnemyKind.Roy, Move.GlassHail) => Stroke.Volley,
        (EnemyKind.Roy, _) => Stroke.Bow,
        (_, Move.Slam or Move.Crush or Move.Fracture) => Stroke.Maul,
        (_, Move.Burn or Move.Flare) => Stroke.Fire,
        (_, Move.Shock) => Stroke.Storm,
        (_, Move.Slow) => Stroke.Frost,
        (_, Move.Siphon or Move.Feed or Move.Collect) => Stroke.Drain,
        (_, Move.Poison or Move.Bloom) => Stroke.Poison,
        (_, Move.Toll or Move.Sentence) => Stroke.Bells,
        (EnemyKind.Ringer or EnemyKind.Tollkeeper, _) => Stroke.Bells,
        (EnemyKind.Kiln or EnemyKind.Smelter or EnemyKind.Cinderling, _) => Stroke.Fire,
        (EnemyKind.Wisp or EnemyKind.Astronomer, _) => Stroke.Storm,
        (EnemyKind.Oracle or EnemyKind.Iva or EnemyKind.Namesake, _) => Stroke.Hex,
        (EnemyKind.Briar or EnemyKind.Gardener, _) => Stroke.Web,
        (EnemyKind.Leech, _) => Stroke.Drain,
        (EnemyKind.Revenant, _) => Stroke.Frost,
        (EnemyKind.Keeper, _) => Stroke.Hook,
        _ => Stroke.Slash
    };

    private static int Approach(int origin, int target, int scale, int frame, Stroke style)
    {
        if (style is not (Stroke.Slash or Stroke.Cross or Stroke.Thrust or Stroke.Maul or Stroke.Hook
            or Stroke.Fangs or Stroke.Claws)) return origin;
        int range = Math.Max(0, Math.Abs(origin - target) - 13 * scale);
        int part = frame switch { 2 or 6 => 3, 3 or 5 => 7, 4 => 8, _ => 0 };
        return origin + Math.Sign(target - origin) * range * part / 8;
    }

    public static void Draw(Layout view, BattleReel reel, int left, int floor, int scale)
    {
        var c = view.Screen;
        int segment = view.Page.Segment;
        var scene = reel[segment];
        int frame = view.Phase;
        int Hero(int seat) => left * (2 * seat + 1) / (2 * reel.Heroes.Length);
        int Foe(int slot) => left + (c.Width - left) * (2 * Array.IndexOf(reel.Slots, slot) + 1) / (2 * reel.Slots.Length);
        bool strike = scene.Kind == BattleReel.Action.Strike;
        bool counter = scene.Kind == BattleReel.Action.Counter;
        var style = strike ? HeroStroke(reel.Heroes[scene.Seat], scene.Skill) :
            counter ? EnemyStroke(reel.Enemies[scene.Subject], scene.Move) : Stroke.Slash;
        int from = strike ? Hero(scene.Seat) : counter ? Foe(scene.Subject) : 0;
        int to = strike ? Foe(scene.Subject) : counter ? Hero(scene.Seat) : 0;
        int actor = Approach(from, to, scale, frame, style);
        int recoil = frame switch { 4 => 2 * scale, 5 => scale, _ => 0 };
        int mid = floor - 3 * scale;
        if (c.HalfColors && counter) Illuminate(c, style, from, to, mid, frame, scale);
        if (c.HalfColors && strike)
            foreach (int i in reel.Slots)
                if (scene.Damage![i] > 0) Illuminate(c, style, from, Foe(i), mid, frame, scale);

        void Player(int seat)
        {
            if (!reel.HeroVisible(seat, segment)) return;
            var kind = reel.Heroes[seat];
            bool acting = strike && scene.Seat == seat;
            bool struck = counter && scene.Seat == seat && recoil > 0;
            bool fallen = scene.Kind == BattleReel.Action.Fall && scene.Seat == seat && frame > 1;
            bool rising = scene.Kind == BattleReel.Action.Raise && scene.Seat == seat && frame < 5;
            var sprite = fallen ? BattlePoses.Fall(frame, true)
                : rising ? BattlePoses.Fall(7 - frame, true)
                : acting ? BattlePoses.Attack(kind, frame) : Sprites.Hero(kind);
            int x = acting ? actor : Hero(seat) - (struck ? recoil : 0);
            sprite.Paint(c, x, floor, struck ? Tone.Red : Sprites.Accent(kind), Tone.Gold, scale);
        }

        void Monster(int slot)
        {
            if (!reel.EnemyVisible(slot, segment)) return;
            var kind = reel.Enemies[slot];
            bool acting = counter && scene.Subject == slot;
            bool struck = scene.Damage?[slot] > 0 && recoil > 0;
            bool fallen = scene.Kind == BattleReel.Action.Fall && scene.Subject == slot && frame > 1;
            var sprite = fallen ? BattlePoses.Fall(frame, false)
                : acting ? BattlePoses.Counter(kind, frame) : Sprites.Monster(kind);
            int x = acting ? actor : Foe(slot) + (struck ? recoil : 0);
            sprite.Paint(c, x, floor, struck ? Tone.Gold : Sprites.Accent(kind),
                Bestiary.Get(kind).Boss ? Tone.Gold : Tone.Red, scale);
        }

        // Draw the moving fighter last, so an adjacent ally cannot mask a swing.
        for (int i = 0; i < reel.Heroes.Length; i++)
            if (!strike || scene.Seat != i) Player(i);
        foreach (int slot in reel.Slots)
            if (!counter || scene.Subject != slot) Monster(slot);
        if (strike) Player(scene.Seat);
        if (counter) Monster(scene.Subject);

        switch (scene.Kind)
        {
            case BattleReel.Action.Arrival:
                Entrance(c, reel.Enemies[scene.Subject], Foe(scene.Subject), (c.Width - left) / reel.Slots.Length, floor, scale, frame);
                break;
            case BattleReel.Action.Guard:
                Ward(c, Hero(scene.Seat), mid, scale, frame, false);
                break;
            case BattleReel.Action.Raise:
            case BattleReel.Action.Drink:
            case BattleReel.Action.Aid:
                bool life = scene.Skill != SkillId.Cover;
                Ward(c, Hero(scene.Seat), mid, scale, frame, life);
                if (frame >= 4 && scene.Amount > 0)
                    c.Text(Hero(scene.Seat) - 5, mid - 3, 10, $"+{scene.Amount}", life ? Tone.Green : Tone.Blue, true);
                break;
            case BattleReel.Action.Brace:
                int a = Hero(scene.Seat), b = Hero(scene.Subject);
                c.Rule(Math.Min(a, b), floor - 1, Math.Abs(a - b), Tone.Teal, '━');
                Ward(c, a, mid, scale, frame, false);
                Ward(c, b, mid, scale, frame, false);
                break;
            case BattleReel.Action.Strike:
                foreach (int i in reel.Slots)
                    if (scene.Damage![i] is > 0 and var amount)
                        Strike(c, style, actor, Foe(i), mid, frame, amount, scale);
                break;
            case BattleReel.Action.Counter:
                Strike(c, style, actor, to, mid, frame, scene.Amount, scale);
                break;
            case BattleReel.Action.Wound:
                int target = scene.Seat >= 0 ? Hero(scene.Seat) : Foe(scene.Subject);
                c.Text(target - 5, mid - (frame - 1) / 2, 10, $"−{scene.Amount}", Tone.Red, true);
                c.Put(target - frame, mid + 1, '·', Tone.Ember);
                c.Put(target + frame, mid - 1, '·', Tone.Ember);
                break;
            case BattleReel.Action.Shout:
                int voice = Hero(scene.Seat) + (Foe(scene.Subject) - Hero(scene.Seat)) * Math.Min(5, frame) / 5;
                c.Text(voice - 1, mid - 1, 3, "╲╲╲", Tone.Gold);
                c.Text(voice, mid, 3, ")))", Tone.Ember);
                c.Text(voice - 1, mid + 1, 3, "╱╱╱", Tone.Gold);
                break;
            case BattleReel.Action.Fall:
                int x = scene.Seat >= 0 ? Hero(scene.Seat) : Foe(scene.Subject);
                for (int i = -2; i <= 2; i++)
                    c.Put(x + i * frame, floor - (frame + i * i) % 6, frame < 5 ? '✦' : '·', Tone.Copper);
                break;
        }
    }
}

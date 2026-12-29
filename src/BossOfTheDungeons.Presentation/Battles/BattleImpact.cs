namespace BossOfTheDungeons.Presentation.Battles;

// Only the settled turn moves. The menu and all values in the forecast stay in place.
internal static class BattleImpact
{
    public const int FrameTime = 65;
    private const int Frames = 7;

    public static int Frame(long elapsed) =>
        elapsed is >= 0 and < Frames * FrameTime ? 1 + (int)(elapsed / FrameTime) : 0;

    public static void Draw(Canvas c, PlayedTurn turn, int[] alive, int left, int floor, int frame)
    {
        var before = turn.Before;
        var after = turn.Result.Next;
        int hero = left / 2;
        int mid = floor - 3;
        if (turn.Command.Kind is ActionKind.Flask or ActionKind.Guard)
        {
            bool drink = turn.Command.Kind == ActionKind.Flask;
            var ink = drink ? Tone.Green : Tone.Blue;
            int rise = (frame - 1) / 2;
            for (int side = -1; side <= 1; side += 2)
            {
                int x = hero + side * (6 + rise);
                if (drink)
                {
                    c.Put(x, floor - 2 * rise, '+', ink);
                    c.Put(x - side * 3, floor - 1 - rise, '·', Tone.Teal);
                }
                else
                {
                    c.Put(x, mid, side < 0 ? '╭' : '╮', ink);
                    c.Put(x, mid + 1, '┃', Tone.Teal);
                    c.Put(x, mid + 2, side < 0 ? '╰' : '╯', ink);
                }
            }
        }

        for (int i = 0; i < alive.Length; i++)
        {
            int slot = alive[i];
            int damage = before.Enemies[slot].Health - after.Enemies[slot].Health;
            if (damage <= 0) continue;
            int enemy = left + (c.Width - left) * (2 * i + 1) / (2 * alive.Length);
            if (frame <= 3 && turn.Command.TargetsEnemy())
            {
                int x = hero + (enemy - hero) * frame / 4;
                var ink = turn.Command.Kind == ActionKind.Interrupt ? Tone.Blue : Tone.Ember;
                c.Text(x - 4, mid - 1, 5, "·─━◆╸", ink);
            }
            else if (frame >= 4)
            {
                int r = frame - 3;
                c.Put(enemy - r, mid - r / 2, '╲', Tone.Gold);
                c.Put(enemy + r, mid + r / 2, '╲', Tone.Ember);
                c.Put(enemy - r, mid + r / 2, '╱', Tone.Ember);
                c.Put(enemy + r, mid - r / 2, '╱', Tone.Gold);
                c.Text(enemy - 4, floor - 2 - r, 9, $"−{damage}", Tone.Gold, true);
            }
        }
        int lost = before.Life - after.Life;
        if (frame >= 5 && lost != 0)
            c.Text(hero - 4, floor + 1 - frame, 9, $"{-lost:+0;−0}", lost > 0 ? Tone.Red : Tone.Green, true);
    }
}

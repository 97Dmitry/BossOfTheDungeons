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
        if (frame is < 1 or > Frames) return;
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
            bool direct = turn.Command.TargetsEnemy() &&
                turn.Result.Events.Any(e => e.Kind == EventKind.Strike && e.Subject == slot);
            if (frame <= 3)
            {
                if (direct) Cast(c, turn.Command, hero, enemy, floor, frame);
            }
            else
            {
                int radius = frame - 3;
                Burst(c, direct ? turn.Command.Skill : SkillId.Basic, enemy, mid, radius);
                Amount(c, enemy, floor - 2 - radius, $"−{damage}", Tone.Gold);
            }
        }
        int lost = before.Life - after.Life;
        if (frame >= 5 && lost != 0)
            Amount(c, hero, floor + 1 - frame, $"{-lost:+0;−0}", lost > 0 ? Tone.Red : Tone.Green);
    }

    private static void Cast(Canvas c, Command command, int hero, int enemy, int floor, int frame)
    {
        int x = hero + (enemy - hero) * frame / 4;
        if (command.Skill == SkillId.FireBall)
        {
            int y = floor - (frame == 2 ? 5 : 4);
            c.Text(x - 6, y, 5, "·─░▒▓", Tone.Ember);
            c.Text(x - 1, y - 1, 3, "▄▄▄", Tone.Ember);
            c.Text(x - 1, y + 1, 3, "▀▀▀", Tone.Ember);
            c.Put(x - 1, y, '█', Tone.Gold);
            c.Put(x + 1, y, '█', Tone.Gold);
            c.Put(x, y, '✦', Tone.Paper, Tone.Ember);
        }
        else if (command.Skill == SkillId.Storm)
        {
            int bolt = enemy + 2 - frame;
            c.Text(bolt - 1, floor - 6, 3, "╲ ╱", Tone.Blue);
            c.Put(bolt, floor - 5, 'ϟ', Tone.Paper);
            c.Text(bolt - 1, floor - 4, 3, "╱┳╲", Tone.Blue);
            c.Put(bolt, floor - 3, 'ϟ', Tone.Paper);
        }
        else
        {
            var ink = command.Kind == ActionKind.Interrupt ? Tone.Blue : Tone.Ember;
            c.Text(x - 4, floor - 4, 5, "·─━◆╸", ink);
        }
    }

    private static void Burst(Canvas c, SkillId skill, int enemy, int mid, int radius)
    {
        var light = skill == SkillId.Storm ? Tone.Paper : Tone.Gold;
        var glow = skill == SkillId.Storm ? Tone.Blue : Tone.Ember;
        c.Put(enemy - radius, mid - radius / 2, '╲', light);
        c.Put(enemy + radius, mid + radius / 2, '╲', glow);
        c.Put(enemy - radius, mid + radius / 2, '╱', glow);
        c.Put(enemy + radius, mid - radius / 2, '╱', light);
        if (skill != SkillId.FireBall) return;
        for (int j = -radius; j <= radius; j += 2)
        {
            int rise = (j * j + radius) % 3;
            c.Put(enemy + j, mid + 2 - rise, '▀', Tone.Gold);
            c.Put(enemy + j, mid + 1 - rise, '·', Tone.Ember);
        }
    }

    private static void Amount(Canvas c, int center, int y, string value, Tone ink)
    {
        int x = center - value.Length / 2;
        c.Fill(x - 1, y, value.Length + 2, 1, Tone.Coal);
        c.Text(x, y, value.Length, value, ink);
    }
}

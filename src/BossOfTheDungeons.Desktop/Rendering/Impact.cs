using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Only a committed turn starts this timeline. It never delays input or touches the simulation.
internal static class Impact
{
    public static void Draw(Canvas c, PlayedTurn turn, float t, int heroX)
    {
        var start = new Vector2(heroX + 104, 351);
        if (turn.Command.Kind is ActionKind.Guard or ActionKind.Flask)
            c.Light(heroX, 390, 206, (turn.Command.Kind == ActionKind.Guard ? Color.CornflowerBlue : Canvas.Teal) * (1 - t));

        var before = turn.Before;
        var after = turn.Result.Next;
        for (int i = 0; i < before.Enemies.Count; i++)
        {
            int damage = before.Enemies[i].Health - after.Enemies[i].Health;
            if (damage <= 0) continue;
            int x = Stage.EnemyX(i, before.Enemies.Count);
            var end = new Vector2(x, 397);
            Color tint = turn.Command.Skill switch
            {
                SkillId.FireBall => Color.OrangeRed,
                SkillId.Storm or SkillId.Nightfall => Color.MediumPurple,
                SkillId.Smoke or SkillId.DoubleStrike => Color.YellowGreen,
                _ => Canvas.Gold
            };
            if (t < .43f)
            {
                if (!turn.Command.TargetsEnemy() ||
                    !turn.Result.Events.Any(e => e.Subject == i && e.Kind == EventKind.Strike)) continue;
                float progress = t / .43f;
                var pos = Vector2.Lerp(start, end, progress);
                pos.Y -= 84 * 4 * progress * (1 - progress);
                c.Light((int)pos.X, (int)pos.Y, 83, tint);
                c.Light((int)pos.X, (int)pos.Y, 30, Color.White);
                continue;
            }
            float phase = Math.Max(0, (t - .43f) / .57f);
            c.Light(x, 397, 140, tint * (1 - phase));
            for (int spark = 0; spark < 22; spark++)
            {
                float angle = spark * 2.4f;
                var velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (90 + spark % 6 * 15);
                var pos = end + velocity * phase + Vector2.UnitY * (95 * phase * phase);
                c.Line(pos, pos - velocity * .08f, 4, tint * (1 - phase));
            }
            c.Label($"−{damage}", x, 343 - (int)(phase * 91), 50, Canvas.Paper, 170, true, true);
        }
    }
}

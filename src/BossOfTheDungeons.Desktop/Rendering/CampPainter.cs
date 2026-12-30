using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class CampPainter(SpriteBatch batch, Illustrations art, Canvas c, ActorRig actors)
{
    private static readonly Skeleton Resident = new(RigType.Blade, .5f, .26f, .75f, 1.8f);

    public void Draw(Journey game, float time, bool still, string? watch)
    {
        var run = game.Run!;
        var cache = run.Cache;
        var walk = game.Courtyard;
        var near = walk.Nearby(cache != null);
        batch.Draw(art.Courtyard, new Rectangle(0, 0, Stage.Width, Stage.Height), Color.White);
        Sparks(207, 259, time);
        Sparks(1190, 579, time + 2.4f);
        c.Light(720, 210, 151, Teal * (.41f + .07f * MathF.Sin(time * 2)));
        if (cache != null)
        {
            c.Light(720, 585, 100, Gold * (.74f + .12f * MathF.Cos(time * 3)));
            c.Gem(720, 574 + (int)(4 * MathF.Sin(time * 3)), 9, Paper);
        }
        actors.Draw((art.Residents, new(160, 0, 532, 724)), Resident, false, 344, 352, 155, time, still, default);
        actors.Draw((art.Residents, new(815, 0, 520, 724)), Resident, false, 1092, 351, 150, time + 1, still, default);
        actors.Draw((art.Residents, new(1528, 0, 530, 724)), Resident, false, 331, 624, 157, time + 3, still, default);
        c.Light(323, 549, 74, Gold * .42f);

        int x = (int)walk.Position.X, y = (int)walk.Position.Y;
        c.Light(x, y - 45, 114, Teal * .26f);
        actors.Draw(art.Standing(run.Hero.Class), Resident, false, x, y, 108 + y / 12,
            time, still, new Pose(Lean: walk.Moving ? .18f : 0), walk.FacingLeft,
            walk.Moving ? walk.Distance * .07f : null);
        foreach (var stop in CampWalk.Stops)
        {
            if (stop.Site == CampSite.Well && cache == null) continue;
            bool focus = (walk.Target ?? near?.Site) == stop.Site;
            var box = stop.Label;
            var tint = focus ? Teal : stop.Site == CampSite.Well ? Gold : Paper;
            string name = stop.Site switch
            {
                CampSite.Fire => $"Отдых · {run.RestPrice} зол.",
                CampSite.Well => $"X  Тайник · {cache!.Price} зол. за {cache.Shards} оск.",
                CampSite.Gate when run.Atlas != null => "К Атласу",
                _ => stop.Name
            };
            c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .91f);
            c.Frame(box, focus ? Teal : Brass);
            c.Gem(box.X, box.Center.Y, 5, focus ? Teal : Gold);
            c.Label(name, box.Center.X, box.Y + 6, 25, tint, box.Width - 18, true, true);
        }
        Header(game, watch);
        c.Fill(0, 706, Stage.Width, 104, Ink * .96f);
        c.Fill(0, 706, Stage.Width, 2, Brass);
        c.Button(CampLayout.Map, "M   Карта", false);
        c.Button(CampLayout.Use, "E   " + (near?.Name ?? (run.Atlas == null ? "Выбрать зал" : "К Атласу")), true);
        c.Button(CampLayout.Exit, "Esc   В меню", false);
        c.Label(c.Hints("WASD   Идти    ·    Щёлкните по месту, чтобы подойти"), 580, 727, 23, Paper, 580, true);
        var note = game.Notice ?? (run.CacheResult is { } result && run.DisplayDepth == CampCache.Floor
            ? result.Opened == true ? $"Смотритель достал свёрток. Осколки +{result.Shards}" : "Тайник остался закрыт."
            : "Прогулка по лагерю не расходует такты.");
        c.Label(note, 580, 758, 22, game.Notice == null ? Teal : Coral, 580, true);
    }

    private void Header(Journey game, string? watch)
    {
        var run = game.Run!;
        var hero = run.Hero;
        string place = run.Atlas == null ? Dungeon.Region(run.DisplayDepth) : "Изнанка";
        string progress = run.Atlas is { } city ? $"Ранг {city.Rank}   ·   Короны {city.Crowns}   ·   Печати {city.Seals.Count}/3" :
            $"Этаж {run.DisplayDepth}   ·   У врат — {game.Gate}";
        c.Fill(0, 0, Stage.Width, 96, Ink * .93f);
        c.Fill(0, 95, Stage.Width, 1, Brass);
        c.Label($"{game.Title}   ·   {place}", 38, 9, 34, Gold, 535, title: true);
        c.Label(progress, 39, 54, 24, Paper, 535);
        c.Label($"{hero.Name}   ·   Ур. {hero.Level}", 729, 13, 27, Paper, 294, true, true);
        c.Label($"Здоровье {hero.Health}/{hero.Stats().Life}", 729, 52, 23, Teal, 294, true);
        c.Label($"Золото {hero.Gold}    ·    Осколки {hero.Shards}", 1155, 14, 27, Gold, 482, true, true);
        c.Label(watch ?? $"{run.Rules.Name}   ·   Сид {run.Seed}", 1155, 51, 22, Muted, 482, true);
    }

    private void Sparks(int x, int y, float t)
    {
        c.Light(x, y, 104, new Color(255, 115, 34) * (.59f + .09f * MathF.Sin(11 * t)));
        for (int i = 0; i < 16; ++i)
        {
            float age = (t * (.42f + .1f * (i % 3)) + i * .618f) % 1;
            int dx = (int)(32 * MathF.Sin(i * 5 + age * 3));
            c.Fill(x + dx, y - (int)(age * 91), 2, 4, Gold * (1 - age));
        }
    }
}

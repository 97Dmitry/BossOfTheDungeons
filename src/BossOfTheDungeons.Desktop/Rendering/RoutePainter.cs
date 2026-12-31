using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Expeditions;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class RoutePainter(Canvas c)
{
    private static readonly District[] Districts = Enum.GetValues<District>();

    public bool Draw(Journey game, Choice choice)
    {
        if (game.Screen is not (Screen.Camp or Screen.Crossroads) && choice.Crossing == null) return false;
        var run = game.Run!;
        c.Fill(698, 59, 708, 301, Ink * .91f);
        c.Frame(new(698, 59, 708, 301), Brass);
        if (run.Atlas == null) Halls(game, run);
        else if (game.Screen == Screen.Camp) Refuge(game, run.Atlas);
        else Voyage(run.Atlas, choice.Crossing);
        return true;
    }

    private void Halls(Journey game, Campaign run)
    {
        int depth = run.DisplayDepth;
        int gate = (depth - 1) / Dungeon.BossInterval * Dungeon.BossInterval + Dungeon.BossInterval;
        int end = depth <= Dungeon.CampaignDepth ? Dungeon.CampaignDepth : Dungeon.FinalDepth;
        c.Label($"{Dungeon.Region(depth)}    ·    Врата {gate}    ·    {game.Gate}", 1052, 70, 29, Gold, 670, true, true);
        Path(end, depth, Dungeon.BossInterval);
        c.Label($"Золото {run.Hero.Gold}   ·   Осколки {run.Hero.Shards}   ·   Отдых за {run.RestPrice} зол.",
            1052, 193, 24, Paper, 663, true);

        int count = CampLayout.HallCount(game);
        for (int i = 0; i < count; ++i)
        {
            var choice = game.Choices[i];
            var (gold, experience, shards, heal) = Rewards.Guaranteed(choice.Hall!);
            var box = CampLayout.Hall(i, count);
            bool focus = i == game.Selected;
            bool secret = choice.Hall!.Route == Route.Secret;
            var tone = focus ? Gold : secret ? Teal : Paper;
            if (focus) c.Fill(box.X, box.Y, box.Width, box.Height, new Color(57, 39, 27));
            c.Frame(box, focus ? Gold : secret ? Teal : Brass * .7f);
            int x = box.Center.X;
            int width = box.Width - 12;
            c.Label(secret ? "Склеп" : choice.Name, x, box.Y + 8, 24, tone, width, true, true);
            c.Label($"+{gold} зол.   +{experience} опыта", x, box.Y + 44, 21, Paper, width, true);
            string bonus = shards > 0 ? $"   +{shards} оск." : "";
            c.Label($"Лечение {heal}%{bonus}", x, box.Y + 76, 21, Teal, width, true);
        }
    }

    private void Path(int total, int current, int interval)
    {
        int X(int index) => total == 1 ? 1052 : 740 + (index - 1) * 624 / (total - 1);
        c.Fill(X(1), 141, X(total) - X(1), 2, Brass);
        c.Fill(X(1), 141, X(current) - X(1), 2, Teal);
        for (int i = 1; i <= total; ++i)
        {
            int x = X(i);
            bool gate = i % interval == 0;
            var tone = i < current ? Teal : i == current ? Gold : gate ? Coral : Muted;
            if (i == current)
            {
                c.Light(x, 142, 41, Gold * .8f);
                c.Gem(x, 142, 14, Gold);
                c.Gem(x, 142, 10, Ink);
            }
            if (gate || i == current) c.Gem(x, 142, i == current ? 6 : 9, tone);
            else c.Fill(x - 4, 138, 8, 8, tone);
            if (total < 20 || gate || i == current || i == 1)
                c.Label(i.ToString(), x, 159, 20, tone, 25, true);
        }
    }

    private void Refuge(Journey game, Atlas city)
    {
        c.Label($"Атлас   ·   Ранг {city.Rank}   ·   Корон {city.Crowns}", 1052, 79, 32, Gold, 656, true, true);
        c.Fill(803, 168, 498, 2, Brass);
        foreach (var id in Districts)
        {
            int x = 803 + (int)id * 166;
            bool heart = id == District.Heart;
            bool taken = city.Seals.Contains(id);
            Color tone = taken ? Teal : heart && !city.HeartOpen ? Coral : Paper;
            c.Gem(x, 169, 19, game.Selected == (int)id ? Gold : Brass);
            c.Gem(x, 169, 15, Ink);
            c.Gem(x, 169, 9, tone);
            c.Label(Atlas.Describe(id).Name, x, 207, 22, tone, 157, true, true);
            c.Label(taken ? "Печать" : heart && !city.HeartOpen ? "Закрыто" : "Открыто", x, 238, 21, tone, 157, true);
        }
        c.Label($"Печати {city.Seals.Count}/3    ·    Золото {game.Run!.Hero.Gold}    ·    Отдых за {game.Run.RestPrice} зол.",
            1052, 302, 24, Paper, 651, true);
    }

    private void Voyage(Atlas city, Crossing? next)
    {
        var visit = next ?? city.Visits[^1];
        string stake = visit.Peril ? "Пролом" : "Дозор";
        int total = visit.Trial ? 4 : visit.District == District.Heart ? 1 : visit.Route.Battles;
        string heading = next == null ? "Возвращение" : $"{visit.Name}    ·    {stake}";
        c.Label($"{heading}    ·    Тревога {next?.Alarm ?? city.Alarm}", 1052, 72, 29, Gold, 662, true, true);
        Path(total, visit.Stage, visit.Trial ? 1 : total);
        c.Label("Везёте", 1052, 191, 23, Teal, 651, true, true);
        c.Label(CampMenu.Cargo(city.Cargo), 1052, 222, 23, Paper, 658, true);
        c.Fill(734, 261, 635, 1, Brass);
        if (next != null)
        {
            c.Label("За победу", 1052, 271, 23, Gold, 651, true, true);
            c.Label(CampMenu.Cargo(next.Prize), 1052, 302, 23, Paper, 658, true);
        }
        else c.Label("При поражении груз пропадёт.", 1052, 288, 24, Coral, 652, true);
    }
}

using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Battles;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class BattlePainter
{
    public static Rectangle Retry => new(48, 12, 185, 42);
    public static Rectangle Undo => new(245, 12, 220, 42);
    public static Rectangle ToReview => new(733, 625, 406, 60);

    private void PracticeButtons(BattlePractice practice)
    {
        c.Button(Retry, "T   Заново", false);
        if (practice.Count > 0) c.Button(Undo, "U   Отменить", false);
    }

    public void DrawPracticeResult(Journey game, float seconds, bool still)
    {
        var practice = game.Practice!;
        var battle = practice.Battle;
        c.Fill(0, 0, Stage.Width, 66, Ink * .95f);
        c.Fill(0, 65, Stage.Width, 1, Gold);
        PracticeButtons(practice);
        c.Label($"Проба хода   ·   {Journey.EncounterName(battle.Room)}", 817, 15, 31, Paper, 663, true, true);
        c.Button(Stage.Journal, "J   Журнал", false);
        c.Light(245, 458, 290, (battle.Won || practice.Returned ? Teal : Coral) * .45f);
        if (!battle.Won && !practice.Returned && battle.Enemies.FirstOrDefault(e => e.Alive) is { } foe)
            Enemy(foe.Kind, foe.Enraged, 245, 725, 385, seconds, still);
        else Hero(practice.Hero.Class, 245, 725, 405, seconds, still);
        var panel = new Rectangle(481, 123, 910, 602);
        c.Fill(panel.X, panel.Y, panel.Width, panel.Height, Ink * .96f);
        c.Frame(panel, Brass, 2);
        c.Label(game.Title, 936, 147, 48, battle.Won || practice.Returned ? Gold : Coral, 840, true, true);
        c.Label($"С действия №{practice.Start + 1}   ·   Без сохранения", 936, 208, 24, Muted, 840, true);
        OutcomeRow(PracticeText.Original(practice), practice.Review.Final, 268, Gold);
        OutcomeRow(PracticeText.Attempt(practice), battle, 383, Teal);
        c.Fill(527, 483, 818, 1, Brass);
        c.Gem(936, 483, 6, Gold);
        c.Paragraph(game.Choices[0].Detail, 527, 514, 818, 27, Paper, 93);
        c.Button(ToReview, "Enter   К разбору", true);
    }

    private void OutcomeRow(string summary, Battle state, int top, Color accent)
    {
        c.Label(summary, 527, top, 27, accent, 818);
        var enemies = state.Enemies.Select(enemy => $"{enemy.Name} {enemy.Health}");
        c.Label($"Жизнь врагов   ·   {string.Join("   ·   ", enemies)}", 527, top + 39, 23, Paper, 818);
    }
}

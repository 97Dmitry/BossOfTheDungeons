using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Desktop;

internal sealed partial class Controls
{
    private static void PlayParty(Journey game, Input input)
    {
        bool notes = game.ReadingPartyNotes;
        if (!notes)
        {
            if (input.Key(Keys.T) || input.Pad(Buttons.LeftTrigger) || input.Hit(BattlePainter.Retry))
            {
                game.RetryPractice();
                return;
            }
            if (input.Key(Keys.U) || input.Pad(Buttons.LeftShoulder) || input.Hit(BattlePainter.Undo))
            {
                game.UndoPractice();
                return;
            }
        }

        int count = game.Choices.Count;
        if (game.Screen != Screen.PartyPractice)
        {
            if (input.Confirm || input.Hit(RoomPainter.CloseReport)) game.Back();
            else if (input.Move != 0) game.Move(input.Move);
            else if (input.Page != 0 || input.Hit(RoomPainter.Previous) || input.Hit(RoomPainter.Next))
            {
                int direction = input.Page != 0 ? input.Page : input.Hit(RoomPainter.Previous) ? -1 : 1;
                game.Select(Stage.Page(game.Selected, count, direction, RoomPainter.ReportRows));
            }
            return;
        }

        if (input.Hit(RoomPainter.Back)) game.Back();
        else if (input.Confirm || input.Hit(RoomPainter.Accept)) game.Confirm();
        else if (input.Key(Keys.P) || input.Pad(Buttons.Y) || input.Hit(RoomPainter.Preview)) game.ForecastPartyAction();
        else if (input.Key(Keys.C) || input.Pad(Buttons.X) || input.Hit(RoomPainter.Compare)) game.InspectParty(compare: true);
        else if (input.Key(Keys.J) || input.Pad(Buttons.Back) || input.Hit(RoomPainter.Details)) game.InspectParty(compare: false);
        else if (input.Move != 0) game.Move(input.Move);
        else if (input.Page != 0) game.Select(Stage.Page(game.Selected, count, input.Page, RoomPainter.Rows));
        else
        {
            if (input.Clicked && input.Point is { } point)
            {
                int index = RoomPainter.CardChoice(game.PartyPractice!.View, point);
                if (index >= 0) { game.Select(index); return; }
            }
            int first = RoomPainter.First(game.Selected, count);
            for (int i = 0; i < count; i++)
            {
                int row = i - first;
                if (input.Number(i) || row is >= 0 and < RoomPainter.Rows && input.Hit(RoomPainter.Option(row)))
                {
                    game.Select(i);
                    return;
                }
            }
        }
    }
}

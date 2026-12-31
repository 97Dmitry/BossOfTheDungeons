namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyCoordinationTests
{
    private static RoomBattle Formation()
    {
        RoomEffect[] effects = [.. Enum.GetValues<Status>().Select(s => new RoomEffect(s, 1, 2, null))];
        RoomHero Hero(int seat) => new(seat, $"Свеча {seat + 1}", CharacterClassEnum.Warrior, 80, 100,
            4, 0, 8, 0, false, true, effects);
        RoomEnemy Foe(int index) => new(index, "Ржавый страж", EnemyKind.Guard, 80, 110, 1, 8, 0, false, effects);
        return new(1, 1, 1, 3, [Hero(0), Hero(1), Hero(2), Hero(3)], [Foe(0), Foe(1), Foe(2)], [], false, false, null);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ThePartnerCanSeeBothPricesAndBothAnswersWithoutScrolling(int width, int height)
    {
        var battle = Formation() with { Brace = new(3, 0, 1, 15, 8) };
        var room = new RoomView(Guid.NewGuid(), 1, 1, 5, 0, ["Предлагает · " + new string('Я', 120)],
            [new("yes-vote", "Подтвердить предложение"), new("no-vote", "Отменить предложение")], Battle: battle);
        Assert.True(battle.ValidFor(room.Seat));
        var page = PartyTerminal.PageFor(room, "Проверьте выбор", null);
        foreach (bool ascii in new[] { false, true })
        {
            string text = Layout.Render(page, 0, 0, width, height, false, ascii: ascii).Text;
            Assert.Contains("Щит к щиту", text);
            Assert.Contains("ход Г4", text);
            Assert.Contains("по 1 маны", text);
            Assert.Contains("Г4 +15 Б", text);
            Assert.Contains("Г1 +8 Б", text);
            Assert.Contains("Свеча 4", text);
            Assert.Contains("Свеча 1", text);
            Assert.Contains("Подтвердить предложение", text);
            Assert.Contains("Отменить предложение", text);
            Assert.DoesNotContain("прогноз", text);
            Assert.All(text.Split('\n'), row => Assert.True(row.Length < width));
        }
        Assert.Equal("yes-vote", PartyTerminal.Parse(room, "5.1")?.Action);
        Assert.Equal("no-vote", PartyTerminal.Parse(room, "5.2")?.Action);
        Assert.Null(PartyTerminal.Parse(room, "?5.1"));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void MarksAndReadinessAreIndependentOfTheLocalForecast(int width, int height)
    {
        var battle = Formation() with { Signals = [new(0, 0, true), new(1, 2, false), new(2, 1, true), new(3, null, true)] };
        var room = new RoomView(Guid.NewGuid(), 1, 1, 3, 3, ["Ход · Свеча 4"],
            [new("brace:0", "Щит к щиту"), new("signal:2", "Предложить цель")], Battle: battle);
        Assert.True(battle.ValidFor(room.Seat));
        var page = PartyTerminal.PageFor(room, null, ["Частный прогноз"]);
        string text = Layout.Render(page, 0, 0, width, height, false).Text;
        Assert.Contains("Цели · Г1→В1 Г2→В3 Г3→В2", text);
        Assert.Contains("Готовы · Г1 Г3 Г4", text);
        Assert.Contains("Частный прогноз", text);
        Assert.True(PartyTerminal.Parse(room, "?3.1")!.Preview);
        Assert.Null(PartyTerminal.Parse(room, "?3.2"));
        Assert.Equal("signal:2", PartyTerminal.Parse(room, "3.2")?.Action);
        Assert.Null(PartyTerminal.Parse(room with { Sequence = 4 }, "3.2"));
    }
}

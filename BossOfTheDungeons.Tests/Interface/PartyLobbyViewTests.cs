using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyLobbyViewTests
{
    [Theory]
    [InlineData(2, 42, 16)]
    [InlineData(4, 42, 16)]
    [InlineData(3, 75, 16)]
    [InlineData(4, 76, 16)]
    [InlineData(4, 120, 36)]
    public void EveryoneCanInspectTheHostRosterAndRulesBeforeConfirmingAndInReview(int size, int width, int height)
    {
        var lobby = new PartyLobby(size, int.MinValue);
        for (int i = 0; i < size; i++)
            Assert.True(lobby.Choose(i, new PartyMember($"Север {i + 1}", CharacterClassEnum.Mage)));
        int revision = lobby.Revision;
        for (int i = 0; i < size - 1; i++) Assert.True(lobby.Confirm(i, revision));

        var page = PartyLobbyView.Build(lobby, size - 1);
        Assert.Equal("Подтвердить", page.Options[0].Label);
        Assert.Equal("Отказаться", page.Options[1].Label);
        Assert.Null(page.Options[0].Blocked);
        var text = Render(page, 0, width, height);
        Assert.Contains($"Готовы {size - 1}/{size}", text);
        Assert.Contains("Хост · Герой 1", text);
        Assert.Contains(Labels.Seed(int.MinValue, compact: true), text);
        Assert.Contains("Находки личные", text);
        Assert.Contains("до конца похода", text);
        Assert.Contains("поражение", text);
        Assert.Null(lobby.Campaign);
        Assert.Equal(revision, lobby.Revision);
        Assert.True(lobby.Confirm(size - 1, revision));
        Assert.NotNull(lobby.Campaign);

        var review = PartyLobbyView.Build(new PartyLobby(lobby.Campaign), 0, readOnly: true);
        Assert.Equal(size, review.Options.Count);
        Assert.DoesNotContain(review.Options, o => o.Label is "Подтвердить" or "Отказаться");
        for (int i = 0; i < size; i++)
        {
            string frame = Render(review, i, width, height);
            Assert.Contains($"Готовы {size}/{size}", frame);
            Assert.Contains($"Север {i + 1}", frame);
            Assert.Contains(Labels.Class(CharacterClassEnum.Mage), frame);
            Assert.Contains("готов", review.Options[i].Value);
        }
    }

    [Fact]
    public void EmptySeatsBlockStartAndChangingAChoiceClearsTheDisplayedConfirmations()
    {
        var lobby = new PartyLobby(2, 37);
        Assert.True(lobby.Choose(0, new PartyMember("Меч", CharacterClassEnum.Warrior)));
        var missing = PartyLobbyView.Build(lobby, 0);
        Assert.NotNull(missing.Options[0].Blocked);
        Assert.Contains("Свободно", Render(missing, 0, 42, 16));
        Assert.True(lobby.Choose(1, new PartyMember("Жар", CharacterClassEnum.Mage)));
        Assert.True(lobby.Confirm(0, lobby.Revision));
        var old = PartyLobbyView.Build(lobby, 0);
        int revision = lobby.Revision;
        Assert.NotNull(old.Options[0].Blocked);
        Assert.Null(old.Options[1].Blocked);
        Assert.True(lobby.Choose(1, new PartyMember("Тень", CharacterClassEnum.Shadow)));
        Assert.False(lobby.Confirm(1, revision));
        var changed = PartyLobbyView.Build(lobby, 0);
        Assert.Null(changed.Options[0].Blocked);
        Assert.Contains("Готовы 0/2", Render(changed, 0, 42, 16));
        Assert.Contains("Готовы 1/2", Render(old, 0, 42, 16));
        Assert.Contains("Жар", Render(old, 3, 42, 16));
        Assert.Contains("Тень", Render(changed, 3, 42, 16));
        Assert.True(lobby.Confirm(1, lobby.Revision));
        var decline = PartyLobbyView.Build(lobby, 0);
        Assert.Contains("Отказ сбросит", Render(decline, 1, 42, 16));
        Assert.True(lobby.Decline(0, lobby.Revision));
        Assert.Contains("Готовы 0/2", Render(PartyLobbyView.Build(lobby, 1), 0, 42, 16));
        Assert.Null(lobby.Campaign);
    }

    private static string Render(Page page, int choice, int width, int height)
    {
        var frame = Layout.Render(page, choice, 0, width, height, color: false);
        var lines = frame.Text.Split('\n');
        Assert.Equal(height, lines.Length);
        Assert.All(lines, line => Assert.True(line.Length < width));
        return frame.Text;
    }
}

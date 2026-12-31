using BossOfTheDungeons.Tests.Network;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyLobbyViewTests
{
    [Theory]
    [InlineData(2, 42, 16)]
    [InlineData(4, 42, 16)]
    [InlineData(3, 75, 16)]
    [InlineData(4, 76, 16)]
    [InlineData(4, 120, 36)]
    public void ReviewShowsTheAgreedRosterAndRulesWithoutOfferingAnotherVote(int size, int width, int height)
    {
        var run = PartyCampaign.Start(
            [.. Enumerable.Range(1, size).Select(i => new PartyMember($"Север {i}", CharacterClassEnum.Mage))], int.MinValue);
        var review = PartyLobbyView.Build(run);
        Assert.Equal(size, review.Options.Count);
        Assert.DoesNotContain(review.Options, o => o.Label is "Подтвердить" or "Отказаться");
        for (int i = 0; i < size; i++)
        {
            string frame = Render(review, i, width, height);
            Assert.Contains("Хост · Герой 1", frame);
            Assert.Contains(Labels.Seed(int.MinValue, compact: true), frame);
            Assert.Contains($"Готовы {size}/{size}", frame);
            Assert.Contains($"Север {i + 1}", frame);
            Assert.Contains(Labels.Class(CharacterClassEnum.Mage), frame);
            Assert.Contains("готов", review.Options[i].Value);
            Assert.Contains("У каждого своя добыча", frame);
            Assert.Contains("до конца похода", frame);
            Assert.Contains("поражение", frame);
        }
        Assert.Empty(run.History);
    }

    [Fact]
    public void ChangingTheGuestClearsReadinessAndInvalidatesTheHostsEarlierVote()
    {
        var room = new PartyRoom(new("Меч", CharacterClassEnum.Warrior), 2, 37,
            new InMemoryJournalStore(() => null, _ => Assert.Fail("Состав ещё не подтверждён.")),
            NetworkJournalJson.Instance, new PartyBoard());
        GameRequest Pick(string prefix)
        {
            var view = room.HostView();
            return view.Request(Assert.Single(view.Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);
        }

        Assert.Empty(room.HostView().Choices);
        Assert.Contains("2. свободно", room.HostView().Lines);
        Assert.True(room.Join("mage", new("Жар", CharacterClassEnum.Mage)).Accepted);
        Assert.True(room.Send(PartyRoom.Local, Pick("allow-")).Accepted);
        var ready = Pick("ready-");
        Assert.True(room.Send(PartyRoom.Local, ready).Accepted);
        var agreed = room.HostView();
        Assert.Contains(agreed.Lines, line => line.Contains("Меч") && line.EndsWith(" · готов", StringComparison.Ordinal));
        Assert.Equal("Сбросить готовность всех", Assert.Single(agreed.Choices).Label);

        room.Leave("mage");
        Assert.Empty(room.HostView().Choices);
        Assert.True(room.Join("shadow", new("Тень", CharacterClassEnum.Shadow)).Accepted);
        Assert.True(room.Send(PartyRoom.Local, Pick("allow-")).Accepted);
        var changed = room.HostView();
        Assert.Contains(agreed.Lines, line => line.Contains("Жар"));
        Assert.Contains(changed.Lines, line => line.Contains("Тень"));
        Assert.DoesNotContain(changed.Lines, line => line.EndsWith(" · готов", StringComparison.Ordinal));
        Assert.False(room.Send(PartyRoom.Local, ready with { Id = Guid.NewGuid() }).Accepted);
        Assert.True(room.Send(PartyRoom.Local, Pick("ready-")).Accepted);
        Assert.True(room.Send(PartyRoom.Local, Pick("reset-")).Accepted);
        Assert.DoesNotContain(room.HostView().Lines, line => line.EndsWith(" · готов", StringComparison.Ordinal));
        Assert.Contains(room.HostView().Choices, c => c.Label == "Подтвердить состав");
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

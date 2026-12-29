namespace BossOfTheDungeons.Tests.Network;

public sealed class PartySectionRoomTests
{
    private const string Owner = PartyRoom.Local;
    private const string Guest = "guest";
    private readonly PartyRoom _room;
    private readonly Dictionary<string, RoomView> _views = [];
    private NetworkJournal? _journal;
    private int _updates;

    public PartySectionRoomTests()
    {
        _room = new(new PartyMember("Лис", CharacterClassEnum.Warrior), 2, 37,
            new InMemoryJournalStore(() => _journal, next => _journal = next), NetworkJournalJson.Instance, new PartyBoard());
        _room.Updated += (client, view) =>
        {
            _views[client] = view;
            _updates++;
        };
        Assert.True(_room.Join(Guest, new("Ива", CharacterClassEnum.Mage)).Accepted);
        Pick(Owner, "allow-");
        Pick(Owner, "ready-");
        Pick(Guest, "ready-");
        _updates = 0;
    }

    private RoomView View(string client) => client == Owner ? _room.HostView() : _views[client];

    private GameRequest Request(string client, string id, bool preview = false)
    {
        var view = View(client);
        return new(view.Attempt, view.Generation, view.Revision, Guid.NewGuid(), id, preview);
    }

    private Reply Pick(string client, string prefix, bool preview = false)
    {
        var choice = Assert.Single(View(client).Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal));
        var answer = _room.Send(client, Request(client, choice.Id, preview));
        Assert.True(answer.Accepted, answer.Message);
        _views[client] = answer.State!;
        return answer;
    }

    [Fact]
    public void NavigationAndFittingArePrivateUntilTheGuestBuysAnItem()
    {
        Pick(Owner, "section-hero");
        var owner = View(Owner);
        Pick(Guest, "section-shop");
        var preview = Pick(Guest, "buy:0", preview: true);
        Assert.Contains(preview.Preview!, line => line.Contains("Примерка"));
        Assert.Equal(0, _updates);
        Assert.Equal(owner.Lines, View(Owner).Lines);
        Assert.Equal(owner.Sequence, View(Owner).Sequence);
        Assert.Equal(owner.Choices, View(Owner).Choices);
        Assert.False(_room.Send(Owner, Request(Owner, "buy:0", preview: true)).Accepted);
        Assert.Empty(_journal!.Commits);

        var purchase = Pick(Guest, "buy:0");
        Assert.Equal(1, purchase.AppliedAt);
        Assert.Equal("buy:0", Assert.Single(_journal.Commits).ActionId);
        Assert.Equal(2, _updates);
        foreach (var client in new[] { Owner, Guest })
        {
            var view = View(client);
            Assert.Equal(1, view.Revision);
            Assert.Contains(view.Choices, c => c.Id == "section-shop");
            Assert.DoesNotContain(view.Choices, c => c.Id == "section-back");
            Assert.DoesNotContain(view.Lines, l => l.Contains("Примерка"));
        }
        Assert.DoesNotContain(View(Owner).Lines, l => l.Contains("buy:0"));
        Assert.Equal(32, _journal.Restore().Heroes[0].Gold);
        Assert.True(_journal.Restore().Heroes[1].Gold < 32);
    }

    [Fact]
    public void TheCurrentSectionGatesForgeActionsAndSharedOffersCloseIt()
    {
        Assert.False(_room.Send(Guest, Request(Guest, "section-forge.999")).Accepted);
        Assert.False(_room.Send(Guest, Request(Guest, "section-contracts")).Accepted);
        Assert.False(_room.Send(Guest, Request(Guest, "section-back")).Accepted);
        Pick(Guest, "section-forge.0");
        var reforge = Request(Guest, "reforge:0:0");
        Assert.Contains(View(Guest).Choices, c => c.Id == reforge.Action);
        Assert.False(_room.Send(Guest, Request(Guest, "sell:0")).Accepted);
        Pick(Guest, "section-back");
        Assert.False(_room.Send(Guest, reforge).Accepted);
        Assert.False(_room.Send(Guest, reforge with { Preview = true }).Accepted);
        Pick(Guest, "section-forge.0");
        Pick(Owner, "enter:shelter");
        Assert.DoesNotContain(View(Guest).Choices, c => c.Id == "section-back");
        Assert.False(_room.Send(Guest, reforge).Accepted);
        Assert.False(_room.Send(Guest, Request(Guest, "section-shop")).Accepted);
        Pick(Guest, "no-");
        Assert.Contains(View(Guest).Choices, c => c.Id == "section-forge.0");
        Assert.Empty(_journal!.Commits);

        Pick(Guest, "section-forge.0");
        Pick(Guest, "reforge:0:0");
        var restored = _journal.Restore();
        Assert.Equal(new PartyDecision.Personal(1, new Decision.Forge(0, 0)), Assert.Single(restored.History));
        Assert.Equal(3 - ItemGenerator.ReforgeCost, restored.Heroes[1].Shards);
        Assert.Contains(View(Guest).Choices, c => c.Id == "section-forge.0");
    }
}

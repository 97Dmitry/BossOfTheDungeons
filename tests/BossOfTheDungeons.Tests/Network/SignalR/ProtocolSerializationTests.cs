using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using BossOfTheDungeons.Application.Workshop;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace BossOfTheDungeons.Tests.Network;

public sealed class ProtocolSerializationTests
{
    private static readonly JsonSerializerOptions Json = ServerOptions();
    private static readonly JoinRequest Guest = new("Ива", CharacterClassEnum.Mage);
    private static readonly GameRequest Move = new(Guid.NewGuid(), 1, 0, Guid.NewGuid(), "guard", Sequence: 42);

    private static JsonSerializerOptions ServerOptions()
    {
        var protocol = new JsonHubProtocolOptions();
        PartyServer.ConfigureJson(protocol);
        return protocol.PayloadSerializerOptions;
    }

    private static JsonObject Payload<T>(T request) => JsonSerializer.SerializeToNode(request, Json)!.AsObject();

    [Theory]
    [InlineData("name")]
    [InlineData("class")]
    [InlineData("protocol")]
    [InlineData("rules")]
    [InlineData("edition")]
    public void JoiningRequiresExplicitIdentityAndVersions(string field)
    {
        var payload = Payload(Guest);
        Assert.True(payload.Remove(field));
        Assert.Throws<JsonException>(() => payload.Deserialize<JoinRequest>(Json));
    }

    [Theory]
    [InlineData("attempt")]
    [InlineData("generation")]
    [InlineData("revision")]
    [InlineData("id")]
    [InlineData("action")]
    [InlineData("sequence")]
    public void CommandsRequireIdentityRevisionScreenAndMenuKey(string field)
    {
        var payload = Payload(Move);
        Assert.True(payload.Remove(field));
        Assert.Throws<JsonException>(() => payload.Deserialize<GameRequest>(Json));
    }

    [Fact]
    public void ACommandCannotReplaceTheScreenNumberWithNull()
    {
        var payload = Payload(Move);
        payload["sequence"] = null;
        Assert.Throws<JsonException>(() => payload.Deserialize<GameRequest>(Json));
    }

    [Fact]
    public void TheOptionalModStampCarriesOnlyAnIdSchemaAndChecksum()
    {
        var claim = Guest with { Mod = new("two-doors", WorkshopCatalog.Schema, new string('a', 64)) };
        var payload = Payload(claim);
        Assert.Equal(claim, payload.Deserialize<JoinRequest>(Json));
        var stamp = payload["mod"]!.AsObject();
        Assert.Equal(["checksum", "id", "schema"], stamp.Select(field => field.Key).Order(StringComparer.Ordinal));
        foreach (var field in stamp.ToArray())
        {
            var invalid = payload.DeepClone();
            invalid["mod"]!.AsObject().Remove(field.Key);
            Assert.Throws<JsonException>(() => invalid.Deserialize<JoinRequest>(Json));
        }
        stamp["path"] = "guest.json";
        Assert.Throws<JsonException>(() => payload.Deserialize<JoinRequest>(Json));
    }

    [Fact]
    public void OptionalFieldsRemainOptionalAndRecoveryAndPreviewRoundTrip()
    {
        var join = Payload(new { Guest.Name, Guest.Class, Guest.Protocol, Guest.Rules, Guest.Edition });
        Assert.Equal(Guest, join.Deserialize<JoinRequest>(Json));
        var command = Payload(new { Move.Attempt, Move.Generation, Move.Revision, Move.Id, Move.Action, Move.Sequence });
        Assert.Equal(Move, command.Deserialize<GameRequest>(Json));

        var stamp = new TransferStamp(Guid.NewGuid(), Move.Attempt, 14, 2, 0, 1, "digest");
        var recovery = Guest with { Seen = 14, Recovery = stamp };
        var preview = Move with { Preview = true };
        Assert.Equal(recovery, Payload(recovery).Deserialize<JoinRequest>(Json));
        Assert.Equal(preview, Payload(preview).Deserialize<GameRequest>(Json));
    }

    [Theory]
    [InlineData("seat", "0")]
    [InlineData("decision", """{"kind":"attack"}""")]
    [InlineData("price", "0")]
    public void GuestsCannotAddFieldsToEitherRequest(string key, string value)
    {
        var join = Payload(Guest);
        join[key] = JsonNode.Parse(value);
        var command = Payload(Move);
        command[key] = JsonNode.Parse(value);
        Assert.Throws<JsonException>(() => join.Deserialize<JoinRequest>(Json));
        Assert.Throws<JsonException>(() => command.Deserialize<GameRequest>(Json));
    }

    [Fact]
    public void ANameAndActionCannotBeNull()
    {
        var join = Payload(Guest);
        join["name"] = null;
        Assert.Throws<JsonException>(() => join.Deserialize<JoinRequest>(Json));
        var command = Payload(Move);
        command["action"] = null;
        Assert.Throws<JsonException>(() => command.Deserialize<GameRequest>(Json));
    }

    [Theory]
    [InlineData("\"Action\":\"guard\"")]
    [InlineData("\"action\":\"guard\",\"action\":\"attack\"")]
    public void TheActionKeyMustHaveExactCasingAndAppearOnce(string field)
    {
        var payload = Payload(Move);
        Assert.True(payload.Remove("action"));
        var json = payload.ToJsonString()[..^1] + "," + field + "}";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GameRequest>(json, Json));
    }

    [Fact]
    public void TheStoryFrameCarriesOneSceneWithoutSendingAnswersOrCommands()
    {
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var board = new PartyBoard();
        var frame = Assert.IsType<RoomStory>(RoomStory.Capture(run, RoomStory.Section));
        var view = new RoomView(Move.Attempt, 1, 0, 1, 1, board.Describe(run, 1, section: RoomStory.Section), [], Story: frame);
        var payload = Payload(view);
        Assert.Equal(frame, payload.Deserialize<RoomView>(Json)!.Story);
        Assert.InRange(JsonSerializer.SerializeToUtf8Bytes(view, Json).Length, 1, PartyWire.MaxPayload);
        Assert.True(frame.Valid());
        Assert.False((frame with { Dialogue = "\u001b[0m" }).Valid());
        Assert.False((frame with { Mood = (StoryMood)99 }).Valid());
        Assert.False((frame with { Chapter = (StoryChapter)99 }).Valid());
        Assert.False((frame with { Speaker = new string('я', 513) }).Valid());
        var scene = payload["story"]!.AsObject();
        Assert.False(scene.ContainsKey("options"));
        Assert.False(scene.ContainsKey("order"));
        Assert.Null(frame.Ending);
        Assert.Null(RoomStory.Capture(run, null));
    }

    [Fact]
    public void TheOnlyVisibleChoiceFieldsAreTheMenuKeyAndLabel()
    {
        var choice = new BoardChoice("yes-3", "Подтвердить предложение", new PartyDecision.Confirm(1, 3));
        var menu = new MenuChoice(choice.Id, choice.Label);
        var view = new RoomView(Move.Attempt, 1, 0, 1, 1, [], [menu]);
        var reply = Payload(new Reply(true, "OK", view));
        var expected = new JsonObject { ["id"] = choice.Id, ["label"] = choice.Label };
        Assert.True(JsonNode.DeepEquals(expected, Payload(choice)));
        Assert.True(JsonNode.DeepEquals(expected, Assert.Single(reply["state"]!["choices"]!.AsArray())));
    }

    [Fact]
    public async Task KestrelRejectsMalformedRequestsAndIncompatibleClientsBeforeAdmission()
    {
        var room = new PartyRoom(new("Лис", CharacterClassEnum.Warrior), 2, 37,
            new InMemoryJournalStore(() => null, _ => Assert.Fail("Unexpected journal write.")),
            NetworkJournalJson.Instance, new PartyBoard());
        await using var server = await PartyServer.StartAsync(room, IPAddress.Loopback, 0);
        using var handler = RelayWire.Pinned(server.Fingerprint);
        await using var client = new HubConnectionBuilder().WithUrl(new Uri(server.Address, PartyWire.Path), options =>
        {
            options.SkipNegotiation = true;
            options.Transports = HttpTransportType.WebSockets;
            options.WebSocketConfiguration = socket =>
                socket.RemoteCertificateValidationCallback = handler.SslOptions.RemoteCertificateValidationCallback;
        }).Build();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        await client.StartAsync(token);

        var missingEdition = new { Guest.Name, Guest.Class, Guest.Protocol, Guest.Rules };
        await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync<Reply>("Join", missingEdition, token));
        var missingScreen = new { Move.Attempt, Move.Generation, Move.Revision, Move.Id, Move.Action };
        await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync<Reply>("Send", missingScreen, token));
        var injected = new { Move.Attempt, Move.Generation, Move.Revision, Move.Id, Move.Action, Move.Sequence, decision = "attack" };
        await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync<Reply>("Send", injected, token));

        foreach (var invalid in new[]
        {
            Guest with { Protocol = 0 }, Guest with { Protocol = RoomProtocol.Version - 1 },
            Guest with { Rules = 0 }, Guest with { Edition = 0 }
        })
        {
            var refusal = await client.InvokeAsync<Reply>("Join", invalid, token);
            Assert.False(refusal.Accepted);
            Assert.Null(refusal.State);
            Assert.Contains($"v{RulesEdition.Version}.{RulesEdition.Party}", refusal.Message);
            Assert.Contains("Обновите клиент", refusal.Message);
        }
        var newer = await client.InvokeAsync<Reply>("Join", Guest with { Edition = RulesEdition.Party + 1 }, token);
        Assert.False(newer.Accepted);
        Assert.Null(newer.State);
        Assert.Contains("Обновите хост", newer.Message);
        Assert.DoesNotContain(room.HostView().Choices, choice => choice.Id.StartsWith("allow-", StringComparison.Ordinal));
        var accepted = await client.InvokeAsync<Reply>("Join", Guest, token);
        Assert.True(accepted.Accepted, accepted.Message);
        Assert.Single(room.HostView().Choices, choice => choice.Id.StartsWith("allow-", StringComparison.Ordinal));
    }
}

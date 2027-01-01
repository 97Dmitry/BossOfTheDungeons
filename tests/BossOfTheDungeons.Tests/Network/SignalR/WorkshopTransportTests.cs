using System.Net;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using BossOfTheDungeons.Infrastructure.Workshop;
using BossOfTheDungeons.Tests.Workshop;

namespace BossOfTheDungeons.Tests.Network;

public sealed class WorkshopTransportTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-coop-");
    public void Dispose() => _folder.Delete(true);

    private static GameRequest Pick(RoomView view, string prefix) =>
        view.Request(Assert.Single(view.Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);

    [Fact]
    public async Task KestrelRefusesGuestOnlyRewardEditThenRunsTheMatchingRouteAcrossBothSeats()
    {
        var pack = ModFile.Read(ModFileTests.Example);
        var room = new PartyRoom(new("Ива", CharacterClassEnum.Warrior), 2, 37, pack, new PartyBoard());
        await using var server = await PartyServer.StartAsync(room, IPAddress.Loopback, 0);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        var updates = Channel.CreateUnbounded<RoomView>();
        await using var client = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
            view => updates.Writer.TryWrite(view), () => updates.Writer.TryComplete(), token);
        var json = JsonNode.Parse(File.ReadAllText(ModFileTests.Example))!;
        var path = Path.Combine(_folder.FullName, "Копия гостя.json");
        var gold = json["rewards"]![0]!;
        JoinRequest Guest()
        {
            File.WriteAllText(path, json.ToJsonString());
            return new("Лис", CharacterClassEnum.Warrior, Mod: ModStamp.From(ModFile.Read(path)));
        }

        gold["gold"] = 26;
        var mismatch = Guest();
        Assert.Equal(pack.Id, mismatch.Mod!.Id);
        var rejected = await client.JoinAsync(mismatch);
        Assert.False(rejected.Accepted);
        Assert.Null(rejected.State);
        Assert.Contains(pack.Checksum, rejected.Message);
        Assert.Contains(mismatch.Mod.Checksum, rejected.Message);
        Assert.Empty(room.HostView().Choices);
        Assert.False(updates.Reader.TryRead(out _));
        gold["gold"] = 25;
        foreach (var item in new[] { gold, json["encounters"]![0]! })
        {
            string original = item["name"]!.GetValue<string>();
            item["name"] = "Подмена";
            var other = await client.JoinAsync(Guest());
            Assert.False(other.Accepted);
            Assert.Contains(pack.Checksum, other.Message);
            Assert.Empty(room.HostView().Choices);
            item["name"] = original;
        }
        var matched = Guest();
        Assert.Equal(ModStamp.From(pack), matched.Mod);
        Assert.True((await client.JoinAsync(matched)).Accepted);

        async Task<RoomView> Snapshot()
        {
            long sequence = room.HostView().Sequence;
            RoomView view;
            do view = await updates.Reader.ReadAsync(token);
            while (view.Sequence < sequence);
            Assert.Equal(1, view.Seat);
            Assert.Equal(ModStamp.From(pack), view.Mod);
            return view;
        }

        void Host(string key)
        {
            var reply = room.Send(PartyRoom.Local, Pick(room.HostView(), key));
            Assert.True(reply.Accepted, reply.Message);
        }

        async Task Visitor(string key)
        {
            var reply = await client.SendAsync(Pick(await Snapshot(), key));
            Assert.True(reply.Accepted, reply.Message);
            Assert.Equal(matched.Mod, reply.State!.Mod);
        }

        Host("allow-");
        Host("ready-");
        await Visitor("ready-");
        var opening = room.HostView().Battle!;
        Assert.Equal(EnemyKind.Guard, Assert.Single(opening.Enemies).Kind);
        Assert.True(opening.ValidFor(0));
        Assert.Equal("Развилка", room.HostView().HallTitle);

        // A running party keeps both the original encounter and its prize.
        gold["gold"] = 50;
        gold["name"] = "Подмена";
        File.WriteAllText(path, json.ToJsonString());
        for (int i = 0; i < 30 && room.HostView().Battle is { } battle; i++)
            if (battle.ActiveSeat == 0) Host("hit:basic:0");
            else await Visitor("hit:basic:0");
        Host("exit:mint");
        Host("yes-");
        await Visitor("yes-");
        var result = await Snapshot();
        Assert.Empty(result.Choices);
        Assert.Contains(result.Lines, l => l.Contains("Маршрут пройден"));
        Assert.Contains(result.Lines, l => l.Contains("золото 57"));
        Assert.Contains(result.Lines, l => l.Contains("[$] Кошель сборщика"));
        Assert.DoesNotContain(result.Lines, l => l.Contains("Подмена"));
        Assert.Single(_folder.GetFiles());
    }
}

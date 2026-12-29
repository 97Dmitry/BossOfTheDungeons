using System.Net;
using System.Net.WebSockets;
using BossOfTheDungeons.Network;

namespace BossOfTheDungeons.Tests.Network;

public sealed class RelayAddressTests
{
    private static readonly string Pin = new('A', 64);
    private static readonly string Room = new('b', 32);

    [Theory]
    [InlineData("https://relay.example:7443")]
    [InlineData("https://RELAY.example:443")]
    [InlineData("https://203.0.113.8")]
    [InlineData("https://[2001:db8::1]:7443")]
    [InlineData("https://127.0.0.1:8123")]
    public void OperatorAndGuestAddressesAreDistinct(string origin)
    {
        var address = new Uri($"{origin}/relay/{Pin.ToLowerInvariant()}");
        Assert.True(RelayAddress.TryParse(address, false, out var relay));
        Assert.False(PartyClient.IsValidAddress(address));
        Assert.Null(relay.Room);
        Assert.Equal(Pin, relay.Fingerprint);
        Assert.Equal(new Uri(origin), relay.Origin);
        var invite = relay.Invitation(Room);
        Assert.True(PartyClient.IsValidAddress(invite));
        Assert.False(RelayAddress.TryParse(invite, false, out _));
        Assert.True(RelayAddress.TryParse(invite, true, out var guest));
        Assert.Equal(relay.Address, guest.Address);
        Assert.Equal(Room, guest.Room);
    }

    [Theory]
    [InlineData("http://relay.example")]
    [InlineData("https://user:pass@relay.example")]
    [InlineData("https://@relay.example")]
    [InlineData("https://relay.example:0")]
    [InlineData("https://relay.example/..")]
    [InlineData("https://relay.example?target=localhost")]
    [InlineData("https://relay.example#")]
    [InlineData("https://re\nlay.example")]
    [InlineData("https://-relay.example")]
    [InlineData("https://relay_service.example")]
    [InlineData("https://0.0.0.0")]
    [InlineData("https://[::]")]
    [InlineData("https://[::ffff:127.0.0.1]")]
    [InlineData("https://[fe80::1%253]")]
    [InlineData("https://127.1")]
    [InlineData("https://224.0.0.1")]
    [InlineData("https://релей.example")]
    public void RejectsAmbiguousOrUnusableOrigins(string origin)
    {
        if (Uri.TryCreate(origin, UriKind.Absolute, out var uri)) Assert.False(RelayAddress.IsOrigin(uri));
        if (Uri.TryCreate($"{origin}/relay/{Pin}/room/{Room}", UriKind.Absolute, out var invitation))
            Assert.False(PartyClient.IsValidAddress(invitation));
    }

    [Fact]
    public void OnlyCanonicalInvitationsAreAccepted()
    {
        string prefix = $"https://relay.example/relay/{Pin}/room/";
        string valid = prefix + Room;
        foreach (string value in new[] {
            "https://room.trycloudflare.com", prefix, prefix + Room.ToUpperInvariant(), valid[..^1],
            valid + "/", valid + "?", valid + "#", valid + "?key=other", valid + " --help", valid + "\r",
            valid.Replace(Pin, Pin[..^1] + "z"), valid.Replace("/relay/", "/a/../relay/"),
            valid.Replace("/room/", "/%72oom/"), valid.Replace("/room/", "//room/") })
            Assert.False(PartyClient.IsValidAddress(new Uri(value)), value);
    }

    [Fact]
    public async Task RelayRequiresTheKeyAndVerifiesBothCertificatesIndependently()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("botd-pins-");
        try
        {
            string config = Path.Combine(folder.FullName, "identity");
            await using var relay = await RelayServer.StartAsync(new(IPAddress.Loopback, 0),
                new Uri("https://127.0.0.1"), config, token);
            string path = Path.Combine(config, "host.key");
            string key = RelayIdentity.ReadToken(path);
            var wrongPin = RelayAddress.ForOperator(relay.Address.Origin, Pin);
            await Assert.ThrowsAnyAsync<WebSocketException>(() => PartyHost.OpenInternet(relay.Address, Pin, token));
            await Assert.ThrowsAnyAsync<WebSocketException>(() => PartyHost.OpenInternet(wrongPin, key, token));

            await using var host = await PartyHost.OpenInternet(relay.Address, key, token);
            Assert.True(RelayAddress.TryParse(host.Address, true, out var guest));
            Assert.DoesNotContain(key, host.Address.AbsoluteUri);
            Assert.NotEqual(host.Fingerprint, guest.Fingerprint);
            Task<PartyClient> Connect(Uri address, string pin) =>
                PartyClient.ConnectAsync(address, pin, _ => { }, () => { }, token);
            await Assert.ThrowsAnyAsync<WebSocketException>(() => Connect(wrongPin.Invitation(guest.Room!), host.Fingerprint));
            await Assert.ThrowsAnyAsync<WebSocketException>(() => Connect(host.Address, guest.Fingerprint));
            await using var client = await Connect(host.Address, host.Fingerprint);
            Assert.False((await client.JoinAsync(new("Лис", CharacterClassEnum.Rogue))).Accepted);
            Assert.Equal(0, await NetworkGame.CheckRelay(["--check-relay", relay.Address.Address.ToString(), "--key-file", path]));
            Assert.Equal(2, await NetworkGame.CheckRelay(["--check-relay", host.Address.ToString(), "--key-file", path]));
            Assert.Equal(2, await NetworkGame.CheckRelay(["--check-relay", relay.Address.Address.ToString(), "--key-file", path, "--review", path]));
        }
        finally { folder.Delete(true); }
    }
}

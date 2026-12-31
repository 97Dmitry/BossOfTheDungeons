using BossOfTheDungeons.Desktop;

namespace BossOfTheDungeons.Tests.Desktop;

public class EntryTests
{
    [Fact]
    public void ReviewOpensTheRecordingWithoutSelectingItAsTheSaveDestination()
    {
        var launch = Launch.Parse(["--review", "slot.sqlite"]);
        Assert.NotNull(launch);
        Assert.Equal("slot.sqlite", launch.Review);
        Assert.Null(launch.Path);
    }

    [Theory]
    [InlineData("--host 127.0.0.1:0 --save group.sqlite --players 4 --seed 18", "127.0.0.1:0", "group.sqlite", 4, 18)]
    [InlineData("--host internet --save host.sqlite", "internet", "host.sqlite", null, null)]
    public void HostKeepsItsOwnSaveAndOptionalRosterSizeAndSeed(
        string args, string host, string path, int? players, int? seed)
    {
        var launch = Launch.Parse(args.Split(' '));
        Assert.NotNull(launch);
        Assert.Equal(host, launch.Host);
        Assert.Equal(path, launch.Path);
        Assert.Equal(players, launch.Players);
        Assert.Equal(seed, launch.Seed);
    }

    [Fact]
    public void RecoveryUsesTheGuestAddressAndTheDownloadedCopy()
    {
        var launch = Launch.Parse(["--adr", "https://example.net", "--recover", "lost.sqlite"]);
        Assert.NotNull(launch);
        Assert.Equal("https://example.net", launch.Guest);
        Assert.Equal("lost.sqlite", launch.Recovery);
        Assert.Null(launch.Host);
    }

    [Fact]
    public void StandingsSelectTheRequestedDayWithoutAnAccountKey()
    {
        var launch = Launch.Parse(["--standings", "https://example.net", "2026-04-04"]);
        Assert.NotNull(launch);
        Assert.Equal("https://example.net", launch.Watch);
        Assert.Equal(new DateOnly(2026, 4, 4), launch.Day);
        Assert.Null(launch.KeyFile);
    }

    [Fact]
    public void DailyExpeditionKeepsTheAccountKeySeparateFromTheSave()
    {
        var launch = Launch.Parse([
            "--expedition", "https://example.net", "--key-file", "watch.key", "--save", "day.sqlite"]);
        Assert.NotNull(launch);
        Assert.Equal("https://example.net", launch.Watch);
        Assert.Equal("watch.key", launch.KeyFile);
        Assert.Equal("day.sqlite", launch.Path);
    }

    [Theory]
    [InlineData("--review save.sqlite --seed 12")]
    [InlineData("--host internet --save team.sqlite --adr other")]
    [InlineData("--players 5 --host internet --save team.sqlite")]
    [InlineData("--host internet")]
    [InlineData("--recover team.sqlite")]
    [InlineData("--adr https://example.net --save solo.sqlite")]
    [InlineData("--standings https://example.net 2026-04-31")]
    [InlineData("--expedition https://example.net --key-file watch.key --no-save")]
    [InlineData("--demo --review slot.sqlite")]
    [InlineData("--adr https://example.net --capture guest.png")]
    [InlineData("--host internet --save group.sqlite --capture host.png")]
    [InlineData("--standings https://example.net --capture board.png")]
    public void InvalidArgumentsCannotLaunchAnotherModeAsAFallback(string args) =>
        Assert.Null(Launch.Parse(args.Split(' ')));
}

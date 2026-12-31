using BossOfTheDungeons.Desktop;

namespace BossOfTheDungeons.Tests.Desktop;

public class EntryTests
{
    [Theory]
    [InlineData("--review slot.sqlite")]
    [InlineData("--host 127.0.0.1:0 --save group.sqlite --players 4 --seed 18")]
    [InlineData("--host internet --save host.sqlite")]
    [InlineData("--adr https://example.net --recover lost.sqlite")]
    [InlineData("--standings https://example.net 2026-04-04")]
    [InlineData("--expedition https://example.net --key-file watch.key --save day.sqlite")]
    public void CanOpenAllClientsFromTheCommandLine(string args) =>
        Assert.NotNull(Launch.Parse(args.Split(' ')));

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
    public void RejectsConflictingEntryModes(string args) =>
        Assert.Null(Launch.Parse(args.Split(' ')));
}

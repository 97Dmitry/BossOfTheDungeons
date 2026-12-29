using BossOfTheDungeons.Cli;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class WatchCommandTests
{
    [Fact]
    public void DefaultSlotsAreScopedByServerPlayerAndUtcDay()
    {
        var origin = new Uri("https://example.org");
        var day = new DateOnly(2026, 12, 31);
        var slot = WatchCommand.DefaultSlot(origin, "Ива", day);
        Assert.Equal("2026-12-31.pglite", Path.GetFileName(slot));
        Assert.DoesNotContain("Ива", Path.GetFileName(Path.GetDirectoryName(slot))!);
        Assert.Equal(slot, WatchCommand.DefaultSlot(new Uri("https://EXAMPLE.ORG:443/"), "Ива", day));
        Assert.NotEqual(slot, WatchCommand.DefaultSlot(origin, "Сокол", day));
        Assert.NotEqual(slot, WatchCommand.DefaultSlot(new Uri("https://example.org:8443"), "Ива", day));
        Assert.NotEqual(slot, WatchCommand.DefaultSlot(origin, "Ива", day.AddDays(1)));
    }
}

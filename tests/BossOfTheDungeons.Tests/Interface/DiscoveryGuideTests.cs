namespace BossOfTheDungeons.Tests.Interface;

public sealed class DiscoveryGuideTests
{
    [Fact]
    public void EveryEnemyHasAHomeAndAdviceWithoutAnAnnouncedMove()
    {
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            var entry = DiscoveryGuide.Enemy(kind);
            Assert.Equal(Bestiary.Get(kind).Name, entry.Name);
            Assert.Contains(". ", entry.Effect);
            Assert.DoesNotContain("начнётся с", entry.Effect);
            Assert.DoesNotContain("следующий приём", entry.Effect);
            Assert.DoesNotContain("→", entry.Effect);
        }
        Assert.Contains("излом", DiscoveryGuide.Enemy(EnemyKind.Keeper).Effect);
        Assert.Contains("Сердце города", DiscoveryGuide.Enemy(EnemyKind.Namesake).Effect);
        Assert.Contains("Алтарь охоты", DiscoveryGuide.Enemy(EnemyKind.Roy).Effect);
        var collector = DiscoveryGuide.Enemy(EnemyKind.Tollkeeper);
        Assert.Contains("Затопленный склеп, этаж 6", collector.Effect);
        Assert.Contains("Взыскание", collector.Effect);
        Assert.Contains("шок", collector.Effect);
    }

    [Fact]
    public void EveryPageNamesAllOfItsSourcesAndUsesTheCurrentSkillRules()
    {
        foreach (var id in Grimoire.All)
        {
            var entry = DiscoveryGuide.Rare(id);
            var skill = Skill.Get(id);
            Assert.Equal(skill.Name, entry.Name);
            Assert.Contains(skill.Description, entry.Effect);
            Assert.Contains("набор", entry.Effect);
            foreach (var kind in Grimoire.Sources(id))
                Assert.Contains(Bestiary.Get(kind).Name, entry.Effect);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => DiscoveryGuide.Rare(SkillId.Basic));
    }

    [Fact]
    public void EachUniqueItemListsItsEffectAndDropSources()
    {
        foreach (var id in Enum.GetValues<UniqueId>().Where(id => id != UniqueId.None))
        {
            var item = Uniques.Get(id);
            var entry = DiscoveryGuide.Unique(id);
            Assert.Equal(item.Name, entry.Name);
            Assert.Contains(item.Effect, entry.Effect);
            Assert.Contains(item.BaseName, entry.Effect);
            foreach (var kind in MonsterLoot.SourcesFor(item.RequiredPath))
                Assert.Contains(Bestiary.Get(kind).Name, entry.Effect);
        }
        Assert.Contains("Бран", DiscoveryGuide.Unique(UniqueId.Reprisal).Effect);
        Assert.Contains("Эхо", DiscoveryGuide.Unique(UniqueId.Reaper).Effect);
        Assert.Contains("Ива", DiscoveryGuide.Unique(UniqueId.Midnight).Effect);
        Assert.Contains("Рой", DiscoveryGuide.Unique(UniqueId.Spindle).Effect);
        Assert.Contains("Садовница", DiscoveryGuide.Unique(UniqueId.TwinFangs).Effect);
        Assert.Contains("Медный литейщик", DiscoveryGuide.Unique(UniqueId.EmberRing).Effect);
        Assert.Throws<ArgumentOutOfRangeException>(() => DiscoveryGuide.Unique(UniqueId.None));
    }

    [Fact]
    public void SecondPhaseGuideGivesTheTimingHealthThresholdAndDamageIncrease()
    {
        var entry = DiscoveryGuide.Mechanic(EventKind.Enrage);
        Assert.Equal("Вторая фаза", entry.Name);
        Assert.Contains("в конце своего хода", entry.Effect);
        Assert.Contains("не больше половины здоровья", entry.Effect);
        Assert.Contains("атаки становятся на 25% сильнее", entry.Effect);
    }

    [Fact]
    public void EachListedMechanicHasAUniqueHeadingAndAnExplanation()
    {
        var kinds = DiscoveryGuide.Mechanics;
        var expected = Enum.GetValues<EventKind>().Except([EventKind.Strike, EventKind.EnemyStrike, EventKind.Death]);
        Assert.Equal(expected, kinds.Order());
        var entries = kinds.Select(DiscoveryGuide.Mechanic).ToArray();
        Assert.Equal(kinds.Count, entries.Select(e => e.Name).Distinct().Count());
        Assert.All(entries, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.Contains(". ", entry.Effect);
        });
    }
}

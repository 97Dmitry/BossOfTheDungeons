using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class ForgeJourneyTests
{
    private static void Pick(Journey game, string label)
    {
        var choice = Assert.Single(game.Choices, row => row.Name == label);
        Assert.Null(choice.Blocked);
        game.Select(game.Choices.ToList().IndexOf(choice));
        game.Confirm();
    }

    private static void LeftHand(Journey game)
    {
        var fitting = game.Choices[game.Selected].Fitting;
        Assert.NotNull(fitting);
        if (fitting.Slot != Slot.Weapon2) game.Adjust(1);
    }

    private static Campaign EarnBlade()
    {
        var source = AtlasCheckpoint.OpenWithoutUniques(47800);
        var run = source.Restart();
        foreach (var decision in source.History.SkipLast(2)) Assert.True(run.Play(decision));
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        Pick(game, "Защита");
        Assert.Equal(Screen.Loot, game.Screen);
        Pick(game, "Клинок света");
        Pick(game, "Открыть Атлас");

        // Spend 1 + 2 + 3 + 3 on upgrades and 4 on the Cistern rune.
        // Its bonus is active only on the first set, even with the same skills.
        Decision[] setup = [
            new Decision.Buy(5), new Decision.Buy(0),
            new Decision.Forge(3), new Decision.Forge(3), new Decision.Forge(3), new Decision.Forge(4),
            new Decision.Inscribe(3, Sigil.Cistern), new Decision.Equip(3, Slot.Ring1),
            new Decision.SwitchSkills(), new Decision.Attune(Aura.Miasma), new Decision.SwitchSkills()
        ];
        foreach (var decision in setup) Assert.True(run.Play(decision));
        Assert.Equal(new Modifier(ItemPropertyType.AddedFire, 10, 1), run.Hero.Inventory.Bag[2].Affixes[3]);
        Assert.Equal(14, run.Hero.Shards);
        Assert.Equal(2, run.Hero.EssenceCount(FireDamage));
        return run;
    }

    [Fact]
    public void TerminalAndDesktopAgreeOnTheRiskAndTheTemperedBladeSurvivesASetChangeAndReview()
    {
        var run = EarnBlade();
        int start = run.History.Count;
        var terminal = new ScriptedTerminal("4", "6", "3", "4", "q") { Width = 120, Height = 36 };
        new EssenceScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint")))
            .Open(2, Slot.Weapon2);
        Assert.Equal(start, run.History.Count);
        Assert.Contains("«Огонь» ×2 · 12 оск.", terminal.Frames[^1]);

        var directory = Directory.CreateTempSubdirectory("botd-build-");
        try
        {
            var store = new SaveStore(Path.Combine(directory.FullName, "run.sqlite"));
            store.Write(run);
            using (var session = CampaignSession.Open(store))
            {
                var game = new Journey(session, run.Seed);
                Pick(game, "Кузня");
                Pick(game, "Клинок света");
                Pick(game, "4. Закалка");
                LeftHand(game);
                var worst = game.Choices[^2];
                Assert.Contains("20%", worst.Name);
                Assert.NotNull(worst.Fitting);
                Assert.Equal(Slot.Weapon2, worst.Fitting.Slot);
                var page = worst.Fitting.Pages[0];
                Compare(page.Left, "Набор I · Без ауры", "436 → 415");
                Compare(page.Right!, "Набор II · Миазмы", "409 → 389");

                void Compare(Fitting.Column set, string title, string change)
                {
                    Assert.Equal(title, set.Title);
                    Assert.Contains(change, string.Join(" ", set.Lines));
                    Assert.Contains(title, terminal.Frames[^2]);
                    Assert.Contains(change, terminal.Frames[^2]);
                }

                Pick(game, "Начать ковку");
                Assert.Contains("14/12", game.Choices[1].Detail);
                Assert.Contains("2/2", game.Choices[1].Detail);
                Assert.Equal(start, game.Run!.History.Count);
                Pick(game, "Подтвердить");
                game.Confirm();
                Pick(game, "Умения");
                Pick(game, "Сменить набор");
                Pick(game, "Снаряжение");
                game.Select(2);
                LeftHand(game);
                Assert.Equal(new Decision.Equip(2, Slot.Weapon2), game.Choices[2].Order);
                game.Confirm();
                Pick(game, "Солёные сады");
                Pick(game, "Обычный");
                Pick(game, "Дозор");
                Pick(game, "Стальной удар");
                Assert.Null(session.SaveError);
            }

            using var restored = CampaignSession.Open(store);
            var review = new Journey(restored, run.Seed);
            var saved = review.Run!;
            Assert.Equal(2, saved.Hero.Shards);
            Assert.Equal(0, saved.Hero.EssenceCount(FireDamage));
            Assert.Equal(new Decision.Temper(2, 3), Assert.Single(saved.History.Skip(start).OfType<Decision.Temper>()));
            review.Review(readOnly: true);
            review.Confirm();
            Assert.Equal(Aura.Miasma, review.ReviewHero!.ActiveSet.Aura);
            var blade = review.ReviewHero.Inventory.Equipped[Slot.Weapon2];
            Assert.Equal(new Modifier(ItemPropertyType.AddedFire, 15, Modifier.ExceptionalTier), blade.Affixes[3]);
            Assert.Equal(saved.LastTurn!.Events, review.Choices[0].Replay!.Result.Events);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void DesktopAndThePartyRoomDistinguishBothRingSlotsWithoutMaterials()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var party = PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Лис", CharacterClassEnum.Mage)], 37);
        foreach (var hero in new[] { run.Hero, party.Heroes[1] })
        {
            hero.GainExperience(10000);
            Assert.True(hero.SwitchSkills());
            Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
            hero.Shards = 0;
            var bag = hero.Inventory.Backpack;
            var ring = new Item(ItemTypeEnum.Ring, null, 2, ItemRate.Common, []);
            bag.Add(ring with { Sigil = Sigil.Cistern });
            Assert.True(hero.Inventory.Equip(bag.Count - 1, Slot.Ring1));
            bag.Add(ring);
            Assert.True(hero.Inventory.Equip(bag.Count - 1, Slot.Ring2));
            bag.Add(ForgeItems.Ring);
        }

        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Pick(game, "Кузня");
        Pick(game, ForgeItems.Ring.Name);
        Pick(game, "2. Закалка");
        Assert.NotNull(game.Choices[^1].Blocked);
        var board = new PartyBoard();
        foreach (var (slot, reserve) in new[] { (Slot.Ring1, "58 → 46"), (Slot.Ring2, "65 → 51") })
        {
            var worst = game.Choices[^2].Fitting;
            Assert.NotNull(worst);
            Assert.Equal(slot, worst.Slot);
            var view = board.FittingPreview(party, 1, "forge.1", $"fit:1:1:temper:{slot}");
            Assert.NotNull(view);
            Assert.Contains("0/2", view[1]);
            Assert.Contains("0/12", view[1]);
            Assert.Contains("0/2", worst.Caption);
            Assert.Contains("0/12", worst.Caption);
            string active = "Огненный шар: 58 → 46 · поджог 25 → 20/такт";
            string inactive = $"Огненный шар: {reserve} · поджог 21 → 17/такт";
            Assert.Contains(active, view);
            Assert.Contains(inactive, view);
            Assert.Contains(active, worst.Comparison.Sets[0].Lines);
            Assert.Contains(inactive, worst.Comparison.Sets[1].Lines);
            game.Adjust(1);
        }
        game.Back();
        game.Back();
        game.Back();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Empty(run.History);
        Assert.Empty(party.History);
        foreach (var hero in new[] { run.Hero, party.Heroes[1] })
        {
            Assert.Same(ForgeItems.Ring, hero.Inventory.Bag[1]);
            Assert.Equal(Sigil.Cistern, hero.Inventory.Equipped[Slot.Ring1].Sigil);
            Assert.Equal(Sigil.None, hero.Inventory.Equipped[Slot.Ring2].Sigil);
            Assert.Equal(0, hero.Shards);
            Assert.Equal(0, hero.EssenceCount(FireDamage));
            Assert.Equal(32, hero.Gold);
            Assert.Equal(3, hero.Flasks);
            Assert.Equal(Aura.Miasma, hero.ActiveSet.Aura);
        }
    }
}

using BossOfTheDungeons.GUI;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PartyBattleViewTests
{
    [Theory]
    [InlineData(42, 16, 2)]
    [InlineData(75, 16, 3)]
    [InlineData(76, 16, 4)]
    [InlineData(120, 36, 4)]
    public void TheActingSeatAloneSeesTheOrderWithActualCostRecipientAndCappedGain(int width, int height, int size)
    {
        var battle = Begin(size, SkillId.Bandage);
        int actor = battle.ActiveSeat!.Value;
        int target = (actor + 1) % size;
        var patient = battle.Members[target];
        patient.Life -= 5;
        int before = patient.Life;
        var order = new PartyCommand(actor, Command.Attack(SkillId.Bandage, target));

        var page = PartyBattleView.Build(battle, actor, order);
        Assert.Null(page.Options[0].Blocked);
        var text = Render(page, 0, width, height);
        Assert.Contains($"Ход · Герой {actor + 1}", text);
        Assert.Contains($"Цель · Герой {target + 1}", text);
        Assert.Contains("Перевязка", text);
        Assert.Contains("4 маны", text);
        Assert.Contains("Жизнь +5", text);
        Assert.DoesNotContain("ответ", text);
        Assert.Equal(before, patient.Life);

        var waiting = PartyBattleView.Build(battle, target, order);
        Assert.All(waiting.Options, option => Assert.NotNull(option.Blocked));
        var field = Render(waiting, 0, width, height);
        Assert.Contains($"Ход · Герой {actor + 1}", field);
        Assert.Contains("Просмотр", field);
        Assert.DoesNotContain("Перевязка", field);
        Assert.True(battle.Play(order));
        Assert.Equal(before + 5, patient.Life);

        var after = PartyBattleView.Build(battle, target);
        var log = Render(after, Index(after, "Журнал"), width, height);
        Assert.Contains($"Герой {actor + 1} → Герой {target + 1}", log);
        Assert.Contains("Перевязка", log);
        Assert.Contains("+5", log);
    }

    [Fact]
    public void CoverShowsOnlyTheBarrierThatFitsAndBlocksAnEmptyResult()
    {
        var battle = Begin(2, SkillId.Cover);
        int seat = battle.ActiveSeat!.Value;
        int target = 1 - seat;
        var ally = battle.Members[target];
        int cap = battle.Heroes[target].Stats().Life / 2;
        ally.Barrier = cap;
        var order = new PartyCommand(seat, Command.Attack(SkillId.Cover, target));
        var blocked = PartyBattleView.Build(battle, seat, order);
        Assert.NotNull(blocked.Options[0].Blocked);
        Assert.Contains("Помощь сейчас ничего не даст", Render(blocked, 0, 42, 16));
        ally.Barrier = cap - 1;
        var page = PartyBattleView.Build(battle, seat, order);
        var text = Render(page, 0, 42, 16);
        Assert.Contains("Прикрытие", text);
        Assert.Contains("Барьер +1", text);
        Assert.Contains("3 маны", text);
        Assert.False(ally.Guarded);
        Assert.True(battle.Play(order));
        Assert.Equal(cap, ally.Barrier);
        Assert.False(ally.Guarded);
    }

    [Theory]
    [InlineData(SkillId.Bandage)]
    [InlineData(SkillId.Cover)]
    [InlineData(SkillId.Shout)]
    public void LoadoutAndDescriptionUseTheManualPriceWithoutInventingAnAttack(SkillId id)
    {
        var hero = Begin(2, id).Heroes[0];
        var plan = SkillPlan.Build(hero, hero.Stats(), id);
        var panel = new Panel();
        SkillInfo.Append(panel, hero, plan);
        Assert.Contains(panel, line => line.Text == Skill.Get(id).Description);
        Assert.DoesNotContain(panel, line => line.Text.Contains("Сила удара", StringComparison.Ordinal));
        Assert.Contains(Labels.Cost(plan), SkillScene.Summary(plan));
        Assert.DoesNotContain("Сила", SkillScene.Summary(plan));
    }

    [Fact]
    public void EnemyPositionsAndHeroSeatsStayDistinctWithProvocationOnBothSides()
    {
        var battle = Begin(2, SkillId.Shout);
        int seat = battle.ActiveSeat!.Value;
        battle.Members[seat].Provoker = 0;
        var order = new PartyCommand(seat, Command.Attack(SkillId.Shout));
        var page = PartyBattleView.Build(battle, seat, order);
        var text = Render(page, 0, 42, 16);
        Assert.Contains("Цель · Враг 1", text);
        Assert.Contains("Окрик", text);
        Assert.Contains("Провокация", text);
        Assert.Contains("Провокатор · Герой 1", Details(page, "Враг 1"));
        Assert.Contains("Провокатор · Враг 1", Details(page, $"Герой {seat + 1}"));

        var blocked = PartyBattleView.Build(battle, seat, new PartyCommand(seat, Command.Attack(SkillId.Shout, 1)));
        Assert.NotNull(blocked.Options[0].Blocked);
        Assert.Contains("Не поддаётся провокации", Render(blocked, 0, 42, 16));
    }

    [Fact]
    public void PreviewNamesEverySpentDoseByOwnerAndIdWithoutChangingTheField()
    {
        var battle = Begin(2, SkillId.DistillVenom);
        int seat = battle.ActiveSeat!.Value;
        var effects = battle.Enemies[0].Effects;
        Assert.True(effects.Apply(Status.Poison, 3, 2, owner: 0));
        Assert.True(effects.Apply(Status.Poison, 5, 2, owner: 1));
        var order = new PartyCommand(seat, Command.Attack(SkillId.DistillVenom));
        var page = PartyBattleView.Build(battle, seat, order);
        var forecast = string.Join(" ", page.Details(0).Select(l => l.Text));
        Assert.Equal(2, effects.Active.Count);
        foreach (var dose in effects.Active)
        {
            string tag = $"#{dose.Id} · Герой {dose.Owner + 1}";
            Assert.Contains(tag, forecast);
            Assert.Contains(tag, Details(page, "Враг 1"));
        }
        Assert.True(battle.Play(order));
        Assert.Empty(effects.Active);
        Assert.Contains("Перегон яда", Details(PartyBattleView.Build(battle, seat), "Журнал"));
    }

    private static PartyBattle Begin(int size, SkillId skill)
    {
        var heroes = Enumerable.Range(0, size).Select(_ =>
        {
            var hero = Character.Create("Дозор", CharacterClassEnum.Mage);
            hero.InParty = true;
            hero.GainExperience(10000);
            hero.Study(skill);
            Assert.True(hero.SetSkill(0, skill));
            return hero;
        }).ToArray();
        Assert.True(heroes[0].Attune(Aura.Challenge));
        return PartyBattle.Begin(heroes, new Dungeon(1, Route.Shelter, [], [Foe(), Foe(EnemyKind.Leech)]), 15);
    }

    private static int Index(Page page, string label) =>
        page.Options.Select(o => o.Label).ToList().FindIndex(s => s.StartsWith(label, StringComparison.Ordinal));

    private static string Details(Page page, string label) =>
        string.Join(" ", page.Details(Index(page, label)).Select(l => l.Text));

    private static string Render(Page page, int choice, int width, int height)
    {
        var frame = Layout.Render(page, choice, 0, width, height, color: false);
        Assert.DoesNotContain('\u001b', frame.Text);
        var rows = frame.Text.Split('\n');
        Assert.Equal(height, rows.Length);
        Assert.All(rows, line => Assert.True(line.Length < width));
        return frame.Text;
    }
}

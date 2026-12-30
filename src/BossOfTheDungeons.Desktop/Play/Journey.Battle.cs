using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    private ActionKind _mode = ActionKind.Attack;
    private (Screen Screen, int Selected) _beforeLog;

    public int Target { get; private set; }
    public Combat? Combat { get; private set; }
    public Command? Action => (Choices[Selected].Order as Decision.Act)?.Command;
    public Forecast? Preview => Choices[Selected].Forecast;
    public PlayedTurn? LastTurn => Screen is Screen.Battle or Screen.Log or Screen.Loot or Screen.Defeat or Screen.Victory
        ? Run?.LastAction : null;

    // Freeze the forecast with its label. Painting a frame never resolves a combat action.
    private void BattleMenu(int selected = 0)
    {
        var battle = Run!.Battle!;
        Combat = new Combat(Run.Hero, battle, Run.Seed);
        Target = battle.Provoker ?? (battle.Enemies[Target].Alive ? Target :
            Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive));

        Choice Describe(Command command)
        {
            var forecast = Combat.Preview(command);
            string detail = forecast == null ? "" : $"Прогноз  {Changes(battle, forecast.Next)}";
            string? blocked = forecast == null ? Combat.Blocked(command) : null;
            string hint;
            if (command.TargetsEnemy())
            {
                var plan = SkillPlan.Build(Run.Hero, Combat.Stats, command.Skill);
                string target = plan.Area ? "Все враги" : "Одна цель";
                string price = $"Мана {command.ManaCost(plan)}";
                if (plan.LifeCost > 0) price += $"   ·   Здоровье {plan.LifeCost}";
                var effects = forecast?.Events.Where(e => e.Kind == EventKind.Afflicted)
                    .Select(e => e.Status).OfType<Status>().Distinct().Select(EffectName) ?? [];
                string effect = string.Join(", ", effects);
                hint = $"{price}   ·   {target}" + (effect.Length > 0 ? $"   ·   {effect}" : "");
            }
            else hint = command.Kind == ActionKind.Guard ? "Защита до следующего хода" : "Фляга не расходует ход";
            return new Choice(Name(command), detail, blocked, new Decision.Act(command), Forecast: forecast, Hint: hint);
        }
        Choice Attack(SkillId skill) => Describe(new Command(_mode, skill, Target));
        Show(Screen.Battle, Dungeon.Region(Run.DisplayDepth),
            [Attack(SkillId.Basic), .. Run.Hero.Skills.Select(Attack), Describe(Command.Guard), Describe(Command.Flask)],
            selected);
    }

    internal static string EffectName(Status effect) => effect switch
    {
        Status.Burn => "Поджог",
        Status.Shock => "Шок",
        Status.Bleed => "Кровь",
        Status.Fracture => "Излом",
        Status.Poison => "Яд",
        _ => effect.ToString()
    };

    private static string Name(Command command) => command.Kind switch
    {
        ActionKind.Guard => "Защита",
        ActionKind.Flask => "Фляга",
        ActionKind.Interrupt => $"Срыв · {Skill.Get(command.Skill).Name}",
        ActionKind.Empower => $"Усиление · {Skill.Get(command.Skill).Name}",
        _ => Skill.Get(command.Skill).Name
    };

    private static string Changes(Battle before, Battle after)
    {
        List<string> parts = [];
        void Delta(int value, string label)
        {
            if (value != 0) parts.Add($"{value:+0;−0} {label}");
        }
        Delta(after.Enemies.Sum(e => e.Health) - before.Enemies.Sum(e => e.Health), "врагам");
        Delta(after.Life - before.Life, "здоровья");
        Delta(after.Barrier - before.Barrier, "барьера");
        Delta(after.Mana - before.Mana, "маны");
        Delta(after.Charge - before.Charge, "заряда");
        if (after.Guarded && !before.Guarded) parts.Add("Защита");
        if (after.Over) parts.Add(after.Won ? "Победа" : "Гибель");
        return parts.Count == 0 ? "Без изменений здоровья и ресурсов" : string.Join(" · ", parts);
    }

    public void Aim(int enemyIndex)
    {
        if (Exiting || Screen != Screen.Battle || Target == enemyIndex) return;
        var battle = Run!.Battle!;
        if (battle.Provoker != null || (uint)enemyIndex >= battle.Enemies.Count || !battle.Enemies[enemyIndex].Alive) return;
        Target = enemyIndex;
        if (_mode == ActionKind.Interrupt && !battle.CanInterrupt(Target)) _mode = ActionKind.Attack;
        BattleMenu(Selected);
    }

    public void Interrupt()
    {
        if (Screen == Screen.Battle && Run!.Battle!.CanInterrupt(Target)) Toggle(ActionKind.Interrupt);
    }

    public void Empower()
    {
        if (Screen == Screen.Battle && Run!.Battle!.CanEmpower(Run.Hero)) Toggle(ActionKind.Empower);
    }

    private void Toggle(ActionKind kind)
    {
        if (Exiting) return;
        _mode = _mode == kind ? ActionKind.Attack : kind;
        BattleMenu(Selected <= Run!.Hero.Skills.Count ? Selected : 0);
    }

    public void Log()
    {
        if (Exiting) return;
        if (Screen == Screen.Log)
        {
            CloseLog();
            return;
        }
        if (Screen is not (Screen.Battle or Screen.Loot or Screen.Defeat or Screen.Victory)) return;
        _beforeLog = (Screen, Selected);
        var review = new BattleReview(Run!, Run!.Encounters[^1]);
        var entries = review.Turns.Select((turn, i) =>
        {
            string detail = Changes(turn.Before, turn.Result.Next);
            int periodic = turn.Result.Events.Where(e => e.Kind == EventKind.Ailment).Sum(e => e.Amount);
            if (periodic > 0) detail += $". Урон состояниями {periodic}.";
            return new Choice($"{i + 1} · {Name(turn.Command)}", detail);
        }).Reverse();
        var opening = review.Opening;
        string start = $"Здоровье {opening.Life} · Барьер {opening.Barrier} · Мана {opening.Mana}";
        Show(Screen.Log, "Журнал боя", [.. entries, new("До первого хода", start)]);
    }

    private void CloseLog()
    {
        if (_beforeLog.Screen == Screen.Battle) BattleMenu(_beforeLog.Selected);
        else Resume(_beforeLog.Screen == Screen.Loot);
    }
}

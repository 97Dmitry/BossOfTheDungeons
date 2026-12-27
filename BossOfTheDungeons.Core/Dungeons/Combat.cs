namespace BossOfTheDungeons.Dungeons;

public sealed class Combat(Character hero, Battle battle, int seed)
{
    public HeroStats Stats { get; } = hero.Stats();

    public string? Blocked(Command command) => Validate(command, out _);

    private string? Validate(Command command, out Forecast? flask)
    {
        flask = null;
        if (battle.Over) return "Бой уже завершён.";
        if (command.Kind != ActionKind.Attack && (command.Skill != SkillId.Basic || command.Target != 0))
            return "Для этого действия не нужны умение и цель.";
        switch (command.Kind)
        {
            case ActionKind.Guard:
                return battle.Guarded ? "Нельзя защищаться два хода подряд." : null;
            case ActionKind.Flask:
                if (battle.Room.Hazards.Contains(Hazard.Drought)) return "Засуха: фляга запечатана.";
                if (battle.Drank) return "Фляга уже использована на этом ходу.";
                if (battle.Flasks == 0) return "Нет зарядов.";
                flask = FlaskEffect.Preview(hero, Stats, battle);
                return flask == null ? "Фляга сейчас ничего не даст." : null;
            case ActionKind.Attack:
                if (command.Skill != SkillId.Basic && !hero.Skills.Contains(command.Skill))
                    return "Умение не установлено.";
                var plan = SkillPlan.Build(hero, Stats, command.Skill);
                if (command.Target < 0 || command.Target >= battle.Enemies.Count ||
                    !battle.Enemies[command.Target].Alive) return "Выберите живую цель.";
                if (plan.Cost > battle.Focus) return $"Требуется {plan.Cost} фокуса.";
                if (plan.LifeCost >= battle.Life) return "Не хватает здоровья.";
                return null;
            default:
                return "Неизвестное действие.";
        }
    }

    public Forecast? Preview(Command command)
    {
        if (Validate(command, out var flask) != null) return null;
        var result = flask ?? new TurnResolver(hero, Stats, battle.Copy(),
            new RunRandom(seed).For(StreamId.Combat, battle.Room.Depth, battle.Round)).Resolve(command);
        result.Next.Contract = battle.Contract?.Advance(command, result.Next, Stats.Life);
        return result;
    }
}

using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Domain.Battles;

public sealed class Combat(Character hero, Battle battle, int seed)
{
    public HeroStats Stats { get; } = hero.Stats();

    public string? Blocked(Command command) => Validate(command, out _);

    private string? Validate(Command command, out Forecast? flask)
    {
        flask = null;
        if (battle.Over) return "Бой уже завершён.";
        if (Skill.IsPartyOnly(command.Skill)) return "Этот приём доступен только в бою отряда.";
        if (battle.HeroReadiness < Initiative.Threshold) return "Герой ещё не готов.";
        if (!command.TargetsEnemy() && (command.Skill != SkillId.Basic || command.Target != 0))
            return "Для этого действия не нужны умение и цель.";
        switch (command.Kind)
        {
            case ActionKind.Guard:
                return battle.Guarded ? "Нельзя защищаться два хода подряд." : null;
            case ActionKind.Flask:
                if (hero.Rules.NoFlask) return "В испытании «Без фляги» пить нельзя.";
                if (battle.Room.Hazards.Contains(Hazard.Drought)) return "Засуха: фляга запечатана.";
                if (battle.Drank) return "В этот ход вы уже пили из фляги.";
                if (battle.Flasks == 0) return "Во фляге нет зарядов.";
                flask = FlaskEffect.Preview(hero, Stats, battle);
                return flask == null ? "Фляга сейчас ничего не даст." : null;
            case ActionKind.Attack:
            case ActionKind.Interrupt:
            case ActionKind.Empower:
                if (command.Skill != SkillId.Basic && !hero.Skills.Contains(command.Skill))
                    return "В активном наборе нет этого умения.";
                var plan = SkillPlan.Build(hero, Stats, command.Skill);
                if (command.Target < 0 || command.Target >= battle.Enemies.Count ||
                    !battle.Enemies[command.Target].Alive) return "Выберите живую цель.";
                if (battle.Provoker is int source && command.Target != source)
                    return $"Провокация: выберите цель «{battle.Enemies[source].Name}».";
                if (command.Kind == ActionKind.Interrupt && !battle.CanInterrupt(command.Target))
                    return battle.InterruptSpent ? "Срыв уже использован." :
                        "Для срыва выберите хранителя или правителя.";
                if (command.Kind == ActionKind.Empower && !battle.CanEmpower(hero))
                    return "Для усиления нужна полная шкала класса.";
                int price = command.ManaCost(plan);
                if (price > Rhythm.OpeningMana(hero, Stats, battle, command)) return $"Не хватает маны. Нужно {price}.";
                if (plan.LifeCost >= battle.Life) return "На этот приём уйдёт вся жизнь. Сначала восстановите её.";
                return null;
            default:
                return "Неизвестное действие.";
        }
    }

    public Forecast? Preview(Command command)
    {
        if (Validate(command, out var flask) != null) return null;
        var random = new RunRandom(seed);
        var action = flask ?? new TurnResolver(hero, Stats, battle.Copy(),
            random.BattleEvent(StreamId.HeroAction, battle.Room.Depth, 0, battle.HeroActions)).Resolve(command);
        var next = action.Next;
        next.HeroInitiative = Stats.InitiativeAt(next.Barrier, next.Slows.Percent);
        next.Contract = battle.Contract?.Observe(next, Stats.Life, flask != null);
        return action;
    }

    internal static Battle Open(Character hero, Battle initial, int seed)
    {
        var random = new RunRandom(seed);
        var opening = new TurnResolver(hero, hero.Stats(), initial.Copy(),
            random.BattleEvent(StreamId.HeroAction, initial.Room.Depth, 0, 0)).Advance(random);
        opening.Next.OpeningEvents = opening.Events;
        return opening.Next;
    }

    internal Forecast? Commit(Command command)
    {
        var action = Preview(command);
        if (action == null || command.Kind == ActionKind.Flask || action.Next.Over) return action;
        var random = new RunRandom(seed);
        var elapsed = new TurnResolver(hero, Stats, action.Next,
            random.BattleEvent(StreamId.HeroAction, battle.Room.Depth, 0, battle.HeroActions)).Advance(random);
        return new Forecast(elapsed.Next, [.. action.Events, .. elapsed.Events]);
    }
}

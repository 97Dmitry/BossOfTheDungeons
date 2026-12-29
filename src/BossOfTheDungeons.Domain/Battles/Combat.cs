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
        if (Skill.IsPartyOnly(command.Skill)) return "Выберите адресата в бою отряда.";
        if (battle.Tactical && battle.HeroReadiness < Initiative.Threshold) return "Герой ещё не готов.";
        if (!command.TargetsEnemy() && (command.Skill != SkillId.Basic || command.Target != 0))
            return "Для этого действия не нужны умение и цель.";
        switch (command.Kind)
        {
            case ActionKind.Guard:
                return battle.Guarded ? "Нельзя защищаться два хода подряд." : null;
            case ActionKind.Flask:
                if (hero.Rules.NoFlask) return "Испытание «Без фляги» запрещает пить из фляги.";
                if (battle.Room.Hazards.Contains(Hazard.Drought)) return "Засуха: фляга запечатана.";
                if (battle.Drank) return "Фляга уже использована на этом ходу.";
                if (battle.Flasks == 0) return "Нет зарядов.";
                flask = FlaskEffect.Preview(hero, Stats, battle);
                return flask == null ? "Фляга сейчас ничего не даст." : null;
            case ActionKind.Attack:
            case ActionKind.Interrupt:
            case ActionKind.Empower:
                if (command.Skill != SkillId.Basic && !hero.Skills.Contains(command.Skill))
                    return "Умение не установлено.";
                var plan = SkillPlan.Build(hero, Stats, command.Skill);
                if (command.Target < 0 || command.Target >= battle.Enemies.Count ||
                    !battle.Enemies[command.Target].Alive) return "Выберите живую цель.";
                if (battle.Provoker is int source && command.Target != source)
                    return $"Провокация: выберите цель «{battle.Enemies[source].Name}».";
                if (command.Kind == ActionKind.Interrupt && !battle.CanInterrupt(command.Target))
                    return battle.InterruptSpent ? "Срыв уже использован." : battle.Tactical
                        ? "Для срыва выберите хранителя или правителя." : "Сорвать можно только тяжёлый приём хранителя.";
                if (command.Kind == ActionKind.Empower && !battle.CanEmpower(hero))
                    return "Для усиления нужна полная шкала класса.";
                int price = command.ManaCost(plan);
                if (price > Rhythm.OpeningMana(hero, Stats, battle, command)) return $"Требуется {price} маны.";
                if (plan.LifeCost >= battle.Life) return "Не хватает здоровья.";
                return null;
            default:
                return "Неизвестное действие.";
        }
    }

    public Forecast? Preview(Command command)
    {
        if (Validate(command, out var flask) != null) return null;
        var random = new RunRandom(seed);
        if (battle.Tactical)
        {
            var action = flask ?? new TurnResolver(hero, Stats, battle.Copy(),
                random.BattleEvent(StreamId.HeroAction, battle.Room.Depth, 0, battle.HeroActions)).Resolve(command);
            var next = action.Next;
            next.HeroInitiative = Stats.InitiativeAt(next.Barrier, next.Slows.Percent);
            next.Contract = battle.Contract?.Observe(next, Stats.Life, flask != null);
            return action;
        }
        // In the Atlas only the round is byte-sized; the encounter number uses the wider field.
        var dice = battle.Room.Visit == null
            ? random.For(StreamId.Combat, battle.Room.Depth, battle.Round)
            : random.For(StreamId.AtlasCombat, battle.Round, battle.Room.Depth - Dungeon.FinalDepth);
        var result = flask ?? new TurnResolver(hero, Stats, battle.Copy(), dice).Resolve(command);
        result.Next.Contract = battle.Contract?.Advance(command, result.Next, Stats.Life);
        return result;
    }

    internal static Battle Open(Character hero, Battle initial, int seed)
    {
        if (!initial.Tactical) return initial;
        var random = new RunRandom(seed);
        var opening = new TurnResolver(hero, hero.Stats(), initial.Copy(),
            random.BattleEvent(StreamId.HeroAction, initial.Room.Depth, 0, 0)).Advance(random);
        opening.Next.OpeningEvents = opening.Events;
        return opening.Next;
    }

    internal Forecast? Commit(Command command)
    {
        var action = Preview(command);
        if (action == null || !battle.Tactical || command.Kind == ActionKind.Flask || action.Next.Over) return action;
        var random = new RunRandom(seed);
        var elapsed = new TurnResolver(hero, Stats, action.Next,
            random.BattleEvent(StreamId.HeroAction, battle.Room.Depth, 0, battle.HeroActions)).Advance(random);
        return new Forecast(elapsed.Next, [.. action.Events, .. elapsed.Events]);
    }
}

using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Battles;

namespace BossOfTheDungeons.Desktop.Play;

// Both modes keep the exact same forecast until a command, target or battle changes.
// The view has no means to commit a turn or grant a workshop reward.
internal sealed record BattleOrders(Character Hero, Battle Battle, Combat Combat, int Target, IReadOnlyList<Choice> Choices)
{
    public Command Action(int selected) => ((Decision.Act)Choices[selected].Order!).Command;

    public int Shift(int delta)
    {
        var enemies = Battle.Enemies;
        int[] alive = [.. Enumerable.Range(0, enemies.Count).Where(i => enemies[i].Alive)];
        return alive[(Array.IndexOf(alive, Target) + delta % alive.Length + alive.Length) % alive.Length];
    }

    public static BattleOrders For(Character hero, Battle battle, int seed, int cursor, ActionKind mode)
    {
        var combat = new Combat(hero, battle, seed);
        int targetIndex = battle.Provoker ?? ((uint)cursor < battle.Enemies.Count && battle.Enemies[cursor].Alive
            ? cursor : Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive));

        Choice Describe(Command command)
        {
            var forecast = combat.Preview(command);
            string detail = forecast == null ? "" : $"Прогноз  {Changes(battle, forecast.Next)}";
            if (battle.Contract is { Active: true } && forecast?.Next.Contract is { Broken: true })
                detail += " · Контракт сорвётся";
            string? blocked = forecast == null ? combat.Blocked(command) : null;
            string hint;
            if (command.TargetsEnemy())
            {
                var plan = SkillPlan.Build(hero, combat.Stats, command.Skill);
                string price = $"Мана {command.ManaCost(plan)}";
                if (plan.LifeCost > 0) price += $"   ·   Здоровье {plan.LifeCost}";
                var effects = forecast?.Events.Where(e => e.Kind == EventKind.Afflicted)
                    .Select(e => e.Status).OfType<Status>().Distinct().Select(EffectName) ?? [];
                string effect = string.Join(", ", effects);
                string bonuses = forecast == null ? "" : PathChanges(forecast.Events);
                string target = battle.Enemies.Count(e => e.Alive) == 1 ? "Одна цель" : plan.TargetDescription;
                hint = $"{price} · {target}";
                if (plan.Spends is { } wound && forecast != null)
                {
                    var spent = forecast.Events.FirstOrDefault(e => e.Kind == EventKind.Discharge);
                    hint += spent.Status == wound ? $" · {WoundSpending.Brief(wound, spent.Amount, spent.Remaining)}"
                        : $" · {WoundSpending.Name(wound)} не сработает";
                }
                if (bonuses.Length > 0) hint += $" · {bonuses}";
                if (effect.Length > 0) hint += $" · {effect}";
            }
            else if (command.Kind == ActionKind.Guard)
                hint = forecast == null ? "" : GuardHint(hero, combat.Stats, battle.Enemies, forecast.Events, party: false);
            else hint = "Фляга не расходует ход";
            return new Choice(Name(command), detail, blocked, new Decision.Act(command), Forecast: forecast, Hint: hint);
        }
        Choice Attack(SkillId skill) => Describe(new Command(mode, skill, targetIndex));
        return new(hero, battle, combat, targetIndex,
            [Attack(SkillId.Basic), .. hero.Skills.Select(Attack), Describe(Command.Guard), Describe(Command.Flask)]);
    }

    internal static string PathChanges(IEnumerable<BattleEvent> events) =>
        string.Join(" / ", events.Where(e => e.Kind == EventKind.PathEffect)
            .Select(e => PathEffectText.Describe(e.Source, e.Amount, e.Status)).Distinct());

    internal static string Targets(IEnumerable<BattleEvent> events, Func<int, string> name)
    {
        var attacks = events.TakeWhile(e => e.Kind is not (EventKind.EnemyMove or EventKind.Reaction or EventKind.Interrupted))
            .Where(e => e.Kind is EventKind.Strike or EventKind.Discharge).ToArray();
        return string.Join(" / ", attacks.GroupBy(e => e.Subject)
            .OrderByDescending(g => g.Any(e => e.PrimaryTarget == g.Key)).Select(group =>
            {
                int hits = group.Count(e => e.Kind == EventKind.Strike);
                string text = $"{group.Key + 1} · {name(group.Key)}";
                if (hits > 1) text += $" ×{hits}";
                var spent = group.FirstOrDefault(e => e.Kind == EventKind.Discharge);
                if (spent.Status is { } status)
                    text += $" · {WoundSpending.Brief(status, spent.Amount, spent.Remaining)}";
                return text;
            }));
    }

    internal static string? ImpactAt(Forecast? forecast, int index)
    {
        if (forecast == null) return null;
        int hits = 0, damage = 0;
        Status? wound = null;
        foreach (var e in forecast.Events)
        {
            if (e.Kind is EventKind.EnemyMove or EventKind.Reaction or EventKind.Interrupted) break;
            if (e.Subject != index) continue;
            if (e.Kind == EventKind.Strike)
            {
                hits++;
                damage += e.Amount;
                wound ??= StrikeWound(e.Skill);
            }
            if (e.Kind == EventKind.Discharge && e.Status is { } spent)
                return $"Удары {hits} · {WoundSpending.Name(spent)} −{e.Amount}";
        }
        if (hits == 0) return null;
        string amount = wound is { } effect
            ? WoundsAfterHit(effect, status => WoundSpending.Remaining(forecast.Next.Enemies[index], status))
            : $"урон {damage}";
        return $"Удары {hits} · {amount}";
    }

    internal static Status? StrikeWound(SkillId skill) => skill is SkillId.FireBall or SkillId.SteelStrike or SkillId.DoubleStrike
        ? Skill.Get(skill).Effect : null;

    internal static string WoundsAfterHit(Status original, Func<Status, int> remaining)
    {
        int left = remaining(original);
        string text = WoundSpending.Balance(original, left);
        if (left > 0) return text;
        if (original != Status.Burn && remaining(Status.Burn) is int burn and > 0)
            text += $" · {WoundSpending.Balance(Status.Burn, burn)}";
        if (original != Status.Poison && remaining(Status.Poison) is int poison and > 0)
            text += $" · {WoundSpending.Balance(Status.Poison, poison)}";
        return text;
    }

    internal static string GuardHint(Character hero, HeroStats stats, IReadOnlyList<Enemy> enemies,
        IEnumerable<BattleEvent> events, bool party)
    {
        var immediate = events.Where(e => e.Kind == EventKind.PathEffect)
            .GroupBy(e => PathEffectText.Describe(e.Source, e.Amount, e.Status), e => enemies[e.Subject].Name)
            .Select(g => $"{g.Key} · {string.Join(", ", g)}").ToArray();
        if (immediate.Length > 0)
        {
            string hint = string.Join(" / ", immediate);
            return hero.Has(Discipline.Antidote)
                ? $"{PathEffectText.OnGuard(hero, stats.HasShield, party)} / {hint}" : hint;
        }
        return PathEffectText.OnGuard(hero, stats.HasShield, party) ?? "Защита до следующего хода";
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

    internal static string Name(Command command) => command.Kind switch
    {
        ActionKind.Revive => $"Воскрешение · Герой {command.Target + 1}",
        ActionKind.Guard => "Защита",
        ActionKind.Flask => "Фляга",
        ActionKind.Interrupt => $"Срыв · {Skill.Get(command.Skill).Name}",
        ActionKind.Empower => $"Усиление · {Skill.Get(command.Skill).Name}",
        _ => Skill.Get(command.Skill).Name
    };

    internal static string Changes(Battle before, Battle after)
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
}

internal interface IBattleInput
{
    BattleOrders? Orders { get; }
    void Back();
    void Confirm();
    void Move(int delta);
    void Adjust(int delta);
    void Select(int index);
    void Aim(int index);
    void Interrupt();
    void Empower();
}

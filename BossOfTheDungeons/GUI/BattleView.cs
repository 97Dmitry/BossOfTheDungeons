namespace BossOfTheDungeons.GUI;

// Both live input and retrospective comparisons use this view. Only BattleScreen
// has a session capable of committing the selected action.
internal sealed class BattleView
{
    private Character Hero { get; }
    private readonly Battle _battle;
    private readonly PlayedTurn? _lastTurn;
    private readonly bool _review;
    private readonly int[] _alive;
    public Combat Combat { get; }
    public int Target { get; private set; }
    public Command[] Commands => [Command.Attack(SkillId.Basic, Target),
        .. Hero.Skills.Select(id => Command.Attack(id, Target)), Command.Guard, Command.Flask];

    public BattleView(Character hero, Battle battle, int seed, int target, PlayedTurn? lastTurn = null, bool review = false)
    {
        Hero = hero;
        _battle = battle;
        _lastTurn = lastTurn;
        _review = review;
        Combat = new Combat(hero, battle, seed);
        _alive = Enumerable.Range(0, battle.Enemies.Count).Where(i => battle.Enemies[i].Alive).ToArray();
        Target = _alive.Contains(target) ? target : _alive[0];
    }

    public void Adjust(int _, int delta) =>
        Target = _alive[(Array.IndexOf(_alive, Target) + delta + _alive.Length) % _alive.Length];

    public Page Build()
    {
        var commands = Commands;
        var combat = Combat;
        var battle = _battle;
        var options = new List<Option>();
        foreach (var action in commands)
        {
            string? blocked = combat.Blocked(action);
            switch (action.Kind)
            {
                case ActionKind.Attack:
                    var plan = SkillPlan.Build(Hero, combat.Stats, action.Skill);
                    options.Add(new(Skill.Get(action.Skill).Name,
                        action.Skill == SkillId.Basic ? $"+{Hero.FocusGain} ф." : Labels.Cost(plan),
                        plan.Area ? Tone.Violet : Tone.Paper, blocked));
                    break;
                case ActionKind.Guard:
                    options.Add(new("Защита", Hero.GuardFocusGain > 0 ? $"+{Hero.GuardFocusGain} ф." : "выпад", Tone.Blue, blocked));
                    break;
                case ActionKind.Flask:
                    options.Add(new("Фляга", $"×{battle.Flasks}", Tone.Green, blocked));
                    break;
            }
        }
        options.Add(new("Осмотреть врага", Color: Tone.Dim));
        if (_lastTurn != null) options.Add(new("Разбор боя", Color: Tone.Dim));
        Forecast? Preview(int i) => i < commands.Length ? combat.Preview(commands[i]) : null;
        Panel Details(int i, Forecast? forecast)
        {
            if (i == commands.Length) return BattleLog.Inspect(battle, Target, combat.Stats.Defense);
            var panel = new Panel();
            if (i < commands.Length) Describe(panel, battle, combat, commands[i], forecast);
            else
            {
                panel.Hint("Enter — разобрать любой ход этого боя.");
                panel.Title("Последнее действие");
                BattleLog.Append(panel, _lastTurn!.Result);
            }
            return panel;
        }
        int depth = battle.Room.Depth;
        var scene = new BattleScene(Hero, battle, combat.Stats, Target, _alive, _lastTurn);
        string prefix = !_review ? "" : battle.Drank ? "После фляги · " : "Разбор · ";
        string floor = Labels.Floor(depth);
        string heading = $"{prefix}{floor} · Ход {battle.Round}/{Battle.RoundLimit}";
        string? status = battle.Contract is { } contract ? ContractScreen.Status(contract) : null;
        return new Page(status == null ? heading : $"{heading} · {status}", options, i => Details(i, Preview(i)))
        {
            CompactTitle = _review || status == null ? heading : $"{floor} Ход {battle.Round} {status}",
            Tag = _review ? "ТОЛЬКО ПРОГНОЗ" : $"{Dungeon.Region(depth)} · {Dungeon.Describe(battle.Room.Route, depth).Name}".ToUpperInvariant(),
            Draw = layout =>
            {
                var turn = Preview(layout.Choice);
                scene.Draw(layout, turn?.Next, Details(layout.Choice, turn), commands.Length);
            },
            Adjust = _alive.Length > 1 ? "цель" : null
        };
    }

    private void Describe(Panel panel, Battle battle, Combat combat, Command action, Forecast? turn)
    {
        if (battle.Contract is { Active: true } && turn?.Next.Contract is { } result)
        {
            if (result.Broken && turn.Next.Life > 0)
                panel.Add(ContractScreen.Violation(result.Kind, action, combat.Stats.Life), Tone.Red);
            else if (result.Fulfilled)
                panel.Add($"Контракт: +{result.Reward.Name}", Tone.Gold);
        }
        if (action.Kind == ActionKind.Flask && turn != null)
        {
            panel.Add(BattleLog.FlaskChanges(turn), Tone.Teal);
        }
        else if (turn != null)
        {
            var after = turn.Next;
            string life = $"Жизнь {battle.Life} → {after.Life}";
            string barrier = battle.Barrier != after.Barrier ? $"   Барьер {battle.Barrier} → {after.Barrier}" : "";
            panel.Add($"{life}{barrier}   Фокус {battle.Focus} → {after.Focus}",
                after.Life < battle.Life ? Tone.Red : Tone.Teal, $"{life}  Б {after.Barrier}  Ф {after.Focus}");
            foreach (var e in turn.Events)
            {
                if (e.Kind == EventKind.Reaction) panel.Add($"↳ {Skill.Get(e.Skill).Name} · −{e.Amount} ф.", Tone.Teal);
                if (e.Kind == EventKind.ReactionMissed)
                    panel.Add($"× {Skill.Get(e.Skill).Name}: нужно {e.Amount} фокуса для реакции.", Tone.Red);
                if (e.Kind == EventKind.Inherit && e.Status is { } legacy)
                    panel.Add($"↳ {after.Enemies[e.Subject].Name} наследует эффект: {Labels.StatusName(legacy)}", Tone.Red);
            }
            for (int i = 0; i < battle.Enemies.Count; i++)
            {
                var enemy = battle.Enemies[i];
                var next = after.Enemies[i];
                if (!enemy.Alive) continue;
                if (i != Target && next.Health == enemy.Health && next.Effects.Active.Count == 0) continue;
                string delta = next.Alive ? $"{enemy.Health} → {next.Health}" : $"повержен (−{enemy.Health})";
                panel.Add($"{enemy.Name}: {delta}", next.Alive ? Tone.Paper : Tone.Green);
                if (next.Alive && next.Effects.Active.Count > 0)
                    panel.Add($"  {Labels.Effects(next.Effects)}", Tone.Violet);
            }
            if (after.Wounds.Active.Count > 0 && !after.Over) panel.Add($"На вас: {Labels.Effects(after.Wounds)}", Tone.Red);
            if (turn.Events.Any(e => e.Kind == EventKind.Enrage))
                panel.Add("Смена фазы · сила атак +25%", Tone.Red);
            if (action.Kind != ActionKind.Flask && !after.Over && after.Enemies[Target].Alive)
            {
                var next = Intent.Read(after.Enemies[Target], after.Wounds);
                var damage = next.Damage(combat.Stats.Defense, after.Wounds);
                panel.Hint($"Цель на следующем ходу: {next.Name}" + (damage > 0 ? $" ({damage})" : ""));
            }
            if (after.Contract is { Active: true, Kind: ContractKind.Abstinence })
                panel.Add($"Без фляги · минимум {EchoContract.MinimumLife(combat.Stats.Life)} жизни в конце хода", Tone.Violet);
            panel.Space();
        }
        switch (action.Kind)
        {
            case ActionKind.Guard:
                panel.Title("Защита  ·  −75% от ударов");
                panel.Add("Предотвращает новые состояния и кражу фокуса. Уже полученные раны продолжают действовать.");
                if (Hero.Has(Talent.Riposte)) panel.Add(Talents.Describe(Talent.Riposte).Effect, Tone.Violet);
                if (Hero.Path == Ascendancy.Guardian) panel.Add(Talents.Describe(Hero.Path).Effect, Tone.Violet);
                break;
            case ActionKind.Flask:
                panel.Title("Фляга  ·  без траты хода");
                panel.Add(Labels.Flask(Hero, Hero.Infusion));
                if (Hero.Infusion != Infusion.None)
                {
                    var infusion = Infusions.Describe(Hero.Infusion);
                    panel.Add($"{infusion.Name} · {infusion.Effect}", Tone.Violet);
                }
                if (Hero.Wears(Relic.Ink)) panel.Add("Чернильный омут восстановит весь фокус.", Tone.Violet);
                if (battle.Flasks < Character.MaxFlasks) panel.Hint($"До заряда: {battle.KillsToCharge} убийств.");
                break;
            default:
                var skill = SkillPlan.Build(Hero, combat.Stats, action.Skill);
                SkillInfo.Append(panel, Hero, skill);
                if (battle.Guarded && Hero.Has(Talent.Riposte)) panel.Add("Ответный выпад ×1,7", Tone.Violet);
                if (skill.Cost > 0 && battle.Focus == combat.Stats.Focus && Hero.Has(Talent.Overload))
                    panel.Add("Перегрузка ×1,6", Tone.Violet);
                if (Hero.Has(Talent.Shatter)) panel.Add(Talents.Describe(Talent.Shatter).Effect, Tone.Violet);
                break;
        }
        if (turn != null)
        {
            panel.Space();
            panel.Title("Прогноз по событиям");
            BattleLog.Append(panel, turn);
        }
    }

    public void Inspect(Menu menu)
    {
        var battle = _battle;
        int index = menu.Choose(new Page("Противники", _alive.Select(i => new Option(battle.Enemies[i].Name)).ToArray(), i =>
        {
            var panel = BattleLog.Inspect(battle, _alive[i], Combat.Stats.Defense);
            panel.Space();
            panel.Hint("Enter — выбрать целью");
            return panel;
        })
        { Aside = i => Illustrations.Target(battle.Enemies[_alive[i]]) }, Array.IndexOf(_alive, Target));
        if (index >= 0) Target = _alive[index];
    }
}

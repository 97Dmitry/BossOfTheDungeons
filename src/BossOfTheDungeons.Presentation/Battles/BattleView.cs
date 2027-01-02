namespace BossOfTheDungeons.Presentation.Battles;

// Forecasts never commit a command. The surrounding screen owns the live session.
internal sealed class BattleView
{
    private Character Hero { get; }
    private readonly Battle _battle;
    private readonly PlayedTurn? _lastTurn;
    private readonly bool _review;
    private readonly int[] _alive;
    private ActionKind _mode = ActionKind.Attack;
    public Combat Combat { get; }
    public string? HallTitle { get; init; }
    public int Target { get; private set; }
    public Command[] Commands => [Attack(SkillId.Basic), .. Hero.Skills.Select(Attack), Command.Guard, Command.Flask];

    private Command Attack(SkillId id) => new(_mode, id, Target);

    public BattleView(Character hero, Battle battle, int seed, int target, PlayedTurn? lastTurn = null,
        bool review = false, bool interrupt = false, bool empower = false)
    {
        Hero = hero;
        _battle = battle;
        _lastTurn = lastTurn;
        _review = review;
        Combat = new Combat(hero, battle, seed);
        _alive = Enumerable.Range(0, battle.Enemies.Count).Where(i => battle.Enemies[i].Alive).ToArray();
        Target = battle.Provoker ?? (_alive.Contains(target) ? target : _alive[0]);
        if (interrupt && target == Target && battle.CanInterrupt(Target)) _mode = ActionKind.Interrupt;
        else if (empower && target == Target && battle.CanEmpower(hero)) _mode = ActionKind.Empower;
    }

    // A different opening may have killed the recorded target or spent the charge.
    // Keep the same skill selected, but never redirect a recorded interrupt.
    public int IndexOfAction(Command recorded) =>
        Array.IndexOf(Commands, recorded.TargetsEnemy() ? Attack(recorded.Skill) : recorded);

    public void Adjust(int _, int delta) =>
        Target = _battle.Provoker ?? _alive[(Array.IndexOf(_alive, Target) + delta + _alive.Length) % _alive.Length];

    public int Choose(Menu menu, int selected, bool fresh = false) => Select(menu, selected, fresh, Build).Index;

    public (int Index, Key Key) Select(Menu menu, int selected, bool fresh, Func<Page> create)
    {
        while (true)
        {
            var (index, key) = menu.Select(create, selected, Adjust, fresh && !_review);
            fresh = false;
            if (key is not (Key.X or Key.F)) return (index, key);
            var requested = key == Key.X ? ActionKind.Interrupt : ActionKind.Empower;
            _mode = _mode == requested ? ActionKind.Attack : requested;
            selected = index <= Hero.Skills.Count ? index : 0;
        }
    }

    public Page Build()
    {
        var commands = Commands;
        var combat = Combat;
        var battle = _battle;
        bool interrupt = _mode == ActionKind.Interrupt;
        bool empower = _mode == ActionKind.Empower;
        var shortcuts = new List<Key>();
        if (_alive.Any(battle.CanInterrupt)) shortcuts.Add(Key.X);
        if (battle.CanEmpower(Hero)) shortcuts.Add(Key.F);
        var options = new List<Option>();
        foreach (var action in commands)
        {
            string? blocked = combat.Blocked(action);
            switch (action.Kind)
            {
                case ActionKind.Attack:
                case ActionKind.Interrupt:
                case ActionKind.Empower:
                    var plan = SkillPlan.Build(Hero, combat.Stats, action.Skill);
                    string price = action.Skill == SkillId.Basic ? $"+{Hero.ManaGain} м." : Labels.Cost(plan);
                    if (interrupt)
                    {
                        price = $"−{action.ManaCost(plan)} м.";
                        if (plan.LifeCost > 0) price += $" −{plan.LifeCost} ж.";
                        if (action.Skill == SkillId.Basic) price += $" +{Hero.ManaGain}";
                    }
                    options.Add(new(Skill.Get(action.Skill).Name, price, plan.Area ? Tone.Violet : Tone.Paper,
                        blocked, blocked != null ? null : interrupt ? "!" : empower ? "◆" : null));
                    break;
                case ActionKind.Guard:
                    options.Add(new("Защита", Hero.Has(Talent.Riposte) ? "выпад" : $"+{Hero.GuardManaGain} м.", Tone.Blue, blocked));
                    break;
                case ActionKind.Flask:
                    options.Add(new("Фляга", Hero.Rules.NoFlask ? "запрет" : $"×{battle.Flasks}", Tone.Green, blocked));
                    break;
            }
        }
        options.Add(new("Осмотреть врага", Color: Tone.Dim));
        if (_lastTurn != null) options.Add(new("Разбор боя", Color: Tone.Dim));
        else if (!_review && battle.OpeningEvents.Count > 0) options.Add(new("До первого хода", Color: Tone.Copper));
        // A new page captures each change of target or stance. Ambient frames only
        // redraw the current page and never need to simulate the same action again.
        var forecasts = commands.Select(command => new Lazy<Forecast?>(() => combat.Preview(command))).ToArray();
        Forecast? Preview(int i) => i < commands.Length && options[i].Blocked == null ? forecasts[i].Value : null;
        Panel Details(int i, Forecast? forecast)
        {
            if (i == commands.Length) return BattleLog.Inspect(battle, Target, combat.Stats, Hero.Has(Discipline.Providence));
            var panel = new Panel();
            if (Hero.Rules.NoFlask && i < commands.Length && commands[i].Kind == ActionKind.Flask)
            {
                panel.Add("Можно лечиться умениями и отдыхать в лагере.");
                return panel;
            }
            if (i < commands.Length) Describe(panel, battle, combat, commands[i], forecast);
            else if (_lastTurn == null) BattleLog.Opening(panel, battle);
            else
            {
                panel.Hint("Enter — разобрать любой ход этого боя.");
                panel.Title("Последнее действие");
                BattleLog.Append(panel, _lastTurn!.Result);
            }
            return panel;
        }
        int depth = battle.Room.Depth;
        var scene = new BattleScene(Hero, battle, combat.Stats, Target, _alive, _lastTurn, interrupt, empower);
        string prefix = !_review ? "" : battle.Drank ? "После фляги · " : "Разбор · ";
        string floor = HallTitle ?? Labels.Encounter(battle.Room);
        string location = battle.Room.Visit is { } visit
            ? $"Круг {visit.Rank} · {(visit.Peril ? "Пролом" : "Дозор")} · Тревога {visit.Alarm}"
            : $"{Dungeon.Region(depth)} · {Dungeon.Describe(battle.Room.Route, depth).Name}";
        string clock = $"Такт {battle.Round}";
        string heading = $"{prefix}{floor} · {clock}/{Battle.RoundLimit}";
        string? status = battle.Contract is { } contract ? ContractScreen.Status(contract) : null;
        return new Page(status == null ? heading : $"{heading} · {status}", options, i => Details(i, Preview(i)))
        {
            CompactTitle = HallTitle != null ? $"{Layout.Clip(HallTitle, 14)} · {battle.Round}/{Battle.RoundLimit}"
                : battle.Room.Visit is { Trial: true } trial
                ? $"{prefix}Испытание {trial.Position} · {battle.Round}/{Battle.RoundLimit}"
                : _review || status == null ? heading : $"{floor} {clock} {status}",
            Tag = _review ? "ТОЛЬКО ПРОГНОЗ" : HallTitle != null ? "МАСТЕРСКАЯ" : location.ToUpperInvariant(),
            Draw = layout =>
            {
                var turn = Preview(layout.Choice);
                scene.Draw(layout, turn, Details(layout.Choice, turn), commands.Length);
            },
            Adjust = _alive.Length > 1 && battle.Provoker == null ? "цель" : null,
            Animated = true,
            Reel = _review ? null : BattleReel.Solo(Hero.Class, battle, _lastTurn),
            Shortcuts = shortcuts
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
            panel.Add($"{life}{barrier}   Мана {battle.Mana} → {after.Mana}",
                after.Life < battle.Life ? Tone.Red : Tone.Teal, $"{life}  Б {after.Barrier}  М {after.Mana}");
            panel.AddRange(HitReport.Solo(after, turn.Events));
            if (action.Kind == ActionKind.Guard &&
                PathEffectText.OnGuard(Hero, combat.Stats.HasShield, party: false) is { } condition)
                panel.Add(condition, Tone.Teal);
            foreach (var e in turn.Events)
            {
                if (e.Kind == EventKind.PathEffect)
                    panel.Add($"{after.Enemies[e.Subject].Name} · {PathEffectText.Describe(e.Source, e.Amount, e.Status)}", Tone.Teal);
                if (e.Kind == EventKind.Purge) panel.Add($"Чистильщик снимет раны у врагов. Всего — {e.Amount}.", Tone.Red);
                if (e.Kind == EventKind.Discharge && e.Status is { } spent)
                    panel.Add($"Враг {e.Subject + 1} · {WoundSpending.Describe(spent, e.Amount, e.Remaining)}", Tone.Ember,
                        $"В{e.Subject + 1} · {WoundSpending.Brief(spent, e.Amount, e.Remaining)}");
                if (e.Kind is EventKind.WoundSpent or EventKind.CopiedPoison || e is { Kind: EventKind.Extend, Status: Status.Burn })
                    panel.Add(BattleLog.Exchange(e, after.Enemies[e.Subject].Name), Tone.Teal);
                if (e.Kind == EventKind.Reaction) panel.Add($"↳ {Skill.Get(e.Skill).Name} · −{e.Amount} м.", Tone.Teal);
                if (e.Kind == EventKind.ReactionMissed)
                    panel.Add($"× Нет реакции: {Skill.Get(e.Skill).Name} · нужно {e.Amount} м.", Tone.Red,
                        $"× {Skill.Get(e.Skill).Name}: нужно {e.Amount} м.");
                if (e.Kind == EventKind.Inherit && e.Status is { } legacy)
                    panel.Add($"↳ {after.Enemies[e.Subject].Name} наследует эффект: {Labels.StatusName(legacy)}", Tone.Red);
            }
            if (action.Kind == ActionKind.Interrupt)
                panel.Add(after.Enemies[action.Target].Alive
                    ? "Метка срыва исчезнет после первого действия цели. Она остановит только тяжёлый приём."
                    : "Цель погибнет. Вы потратите срыв впустую.", Tone.Gold);
            var rhythm = Rhythm.For(Hero.Class);
            if (action.Kind == ActionKind.Empower || battle.BuffTurns > 0)
                panel.Add($"{rhythm.Name}: {rhythm.Effect} После хода: {after.BuffTurns} х.", Tone.Gold);
            else if (battle.Charge != after.Charge)
                panel.Add($"{rhythm.Resource} {battle.Charge} → {after.Charge}/{rhythm.Limit}" +
                    (after.CanEmpower(Hero) && !after.Over ? $" · F {rhythm.Name}" : ""), Tone.Copper);
            for (int i = 0; i < battle.Enemies.Count; i++)
            {
                var enemy = battle.Enemies[i];
                var next = after.Enemies[i];
                if (!enemy.Alive) continue;
                if (i != Target && next.Health == enemy.Health && next.Effects.Active.Count == 0 &&
                    (next.Initiative == enemy.Initiative && next.AllySource == enemy.AllySource)) continue;
                if (next.Alive && enemy.AllySource != next.AllySource)
                    panel.Add($"{enemy.Name}: связь разорвётся.", Tone.Teal);
                string delta = next.Alive ? $"{enemy.Health} → {next.Health}" : $"погибнет (−{enemy.Health})";
                panel.Add($"{enemy.Name}: {delta}", next.Alive ? Tone.Paper : Tone.Green);
                if (next.Alive && next.Initiative != enemy.Initiative)
                    panel.Add($"  Инициатива {TacticalInfo.Speed(enemy.Initiative)} → {TacticalInfo.Speed(next.Initiative)}", Tone.Teal);
                if (next.Alive && next.Effects.Active.Count > 0)
                    panel.Add($"  {Labels.Effects(next.Effects, battle.Time)}", Tone.Violet);
                if (!next.Alive && enemy.Catalyst != Catalyst.None)
                    panel.Add($"  Аура «{Bestiary.Aura(enemy.Catalyst).Name}» спадёт.", Tone.Teal);
            }
            if (after.Wounds.Active.Count > 0 && !after.Over) panel.Add($"На вас: {Labels.Effects(after.Wounds, battle.Time)}", Tone.Red);
            if (turn.Events.Any(e => e.Kind == EventKind.Enrage))
                panel.Add("Смена фазы · сила атак +25%", Tone.Red);
            if (after.Contract is { Active: true, Kind: ContractKind.Abstinence })
                panel.Add($"Без фляги · минимум {EchoContract.MinimumLife(combat.Stats.Life)} жизни после каждого действия и урона от ран", Tone.Violet);
            panel.Space();
        }
        PrayerScreen.Status(panel, battle.Prayer, battle.PrayerTriggered, battle.Over);
        if (battle.Provoker is int source)
            panel.Add(action.Kind == ActionKind.Flask && turn is { Next.Provoker: null }
                ? "Фляга снимет провокацию." : $"Провокация · основная цель — {battle.Enemies[source].Name}.", Tone.Red);
        if (turn != null && turn.Next.HeroInitiative != battle.HeroInitiative)
            panel.Add($"Ваша инициатива {TacticalInfo.Speed(battle.HeroInitiative)} → {TacticalInfo.Speed(turn.Next.HeroInitiative)}", Tone.Teal);
        panel.Hint($"Время {TacticalInfo.Time(battle.Time)} т. · Только ваше действие");
        if (battle.Enemies.FirstOrDefault(e => e.Alive && e.Catalyst != Catalyst.None) is { } host)
        {
            var aura = Bestiary.Aura(host.Catalyst);
            panel.Add($"◆ {host.Name} · {aura.Name}. {aura.Effect}", Tone.Gold);
        }
        switch (action.Kind)
        {
            case ActionKind.Guard:
                panel.Title("Защита  ·  −75% от ударов");
                panel.Add("Действует до вашего следующего хода. Защищаться дважды подряд нельзя.");
                panel.Add("Удары врага не наложат новые состояния и не отнимут ману. Старые раны продолжат наносить урон.");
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
                if (Hero.Wears(Relic.Ink)) panel.Add("Чернильный омут восстановит всю ману.", Tone.Violet);
                if (battle.Flasks < Character.MaxFlasks)
                    panel.Hint(Hero.Keepsake == Keepsake.Lens ? "С Линзой убийства не пополняют флягу."
                        : $"Убийств до заряда фляги · {battle.KillsToCharge}");
                break;
            default:
                var skill = SkillPlan.Build(Hero, combat.Stats, action.Skill);
                if (action.Kind == ActionKind.Interrupt)
                    panel.Add($"Срыв стоит ещё {Battle.InterruptCost} маны до удара. Один раз за бой, только по выбранной цели.", Tone.Gold);
                SkillInfo.Append(panel, Hero, skill);
                if (battle.Guarded && Hero.Has(Talent.Riposte)) panel.Add("Ответный выпад ×1,7", Tone.Violet);
                if (skill.Cost > 0 && Rhythm.OpeningMana(Hero, combat.Stats, battle, action) == combat.Stats.Mana && Hero.Has(Talent.Overload))
                    panel.Add("Перегрузка ×1,6", Tone.Violet);
                if (Hero.Has(Talent.Shatter)) panel.Add(Talents.Describe(Talent.Shatter).Effect, Tone.Violet);
                break;
        }
        if (Hero.ActiveSet.Aura != Aura.None)
        {
            var aura = Auras.Describe(Hero.ActiveSet.Aura);
            panel.Add($"{aura.Name} · {aura.Effect}", Tone.Blue);
        }
        if (battle.BuffTurns == 0 && action.Kind != ActionKind.Empower)
        {
            var rhythm = Rhythm.For(Hero.Class);
            panel.Hint($"{rhythm.Resource}: {rhythm.Builds} При полной шкале нажмите F для усиления.");
        }
        if (turn != null)
        {
            panel.Space();
            panel.Title("Только ваше действие");
            BattleLog.Append(panel, turn.Next, turn.Events);
        }
    }

    public void Inspect(Menu menu)
    {
        var battle = _battle;
        int index = menu.Choose(new Page("Противники", _alive.Select(i => new Option(battle.Enemies[i].Name)).ToArray(), i =>
        {
            var panel = BattleLog.Inspect(battle, _alive[i], Combat.Stats, Hero.Has(Discipline.Providence));
            panel.Space();
            panel.Hint(battle.Provoker is int provoker && _alive[i] != provoker
                ? "Вас спровоцировал другой враг. Вы можете атаковать только его." : "Enter — выбрать целью");
            return panel;
        })
        {
            Animated = true,
            Aside = i => Illustrations.Target(battle.Enemies[_alive[i]], battle.Time)
        }, Array.IndexOf(_alive, Target));
        if (index >= 0) Target = battle.Provoker ?? _alive[index];
    }
}

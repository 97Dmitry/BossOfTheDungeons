namespace BossOfTheDungeons.Presentation.Battles;

internal static class BattleLog
{
    // A flask can spend a charge for an infusion or a cleanse at full health.
    // Report only the changes that actually occurred, including capped bonuses.
    public static string FlaskChanges(Forecast turn, bool brief = false)
    {
        var changes = new List<string>();
        foreach (var group in turn.Events.GroupBy(e => e.Kind))
        {
            var first = group.First();
            int n = first.Amount;
            switch (group.Key)
            {
                case EventKind.Flask when n > 0: changes.Add(brief ? $"Ж+{n}" : $"жизнь +{n}"); break;
                case EventKind.Barrier: changes.Add(brief ? $"Б+{n}" : $"барьер +{n}"); break;
                case EventKind.Mana: changes.Add(brief ? $"М+{n}" : $"мана +{n}"); break;
                case EventKind.Cleanse: changes.Add($"снято {n}"); break;
                case EventKind.Extinguish: changes.Add($"погашено {group.Count()}"); break;
                case EventKind.Extend: changes.Add($"продлено {group.Sum(e => e.Amount)}"); break;
                case EventKind.Afflicted:
                    string effect = group.All(e => e.Status == first.Status) && first.Status is { } status
                        ? Labels.StatusName(status) : "эффекты";
                    changes.Add($"{effect} ×{group.Count()}");
                    break;
            }
        }
        return string.Join(brief ? " " : " · ", changes);
    }

    public static string Exchange(BattleEvent e, string name) => e.Kind switch
    {
        EventKind.WoundSpent when e.Status == Status.Burn => $"поджог −1 х. → барьер +{e.Amount} · {name}",
        EventKind.WoundSpent => $"−2 дозы яда → мана +{e.Amount} · {name}: первый удар сквозь блок",
        EventKind.CopiedPoison => $"Парные клыки: {name} · яд на {e.Amount} х.",
        EventKind.Extend => $"Кольцо углей: {name} · поджог +1 х.",
        _ => throw new ArgumentOutOfRangeException(nameof(e))
    };

    public static void Opening(Panel panel, Battle opening)
    {
        if (opening.OpeningEvents.Count == 0) return;
        panel.Title("До первого хода героя");
        Append(panel, opening, opening.OpeningEvents);
    }

    public static void Append(Panel panel, Forecast turn) => Append(panel, turn.Next, turn.Events);

    public static void Append(Panel panel, Battle battle, IEnumerable<BattleEvent> events)
    {
        foreach (var e in events)
        {
            var name = e.Subject < 0 ? "" : battle.Enemies[e.Subject].Name;
            string effect = e.Status is { } status ? Labels.StatusName(status) : "";
            string crit = e.Critical ? " · крит!" : "";
            int n = e.Amount;
            var (text, color) = e.Kind switch
            {
                EventKind.Strike => ($"{name}: −{n}{crit}", e.Critical ? Tone.Gold : Tone.Paper),
                EventKind.Afflicted => ($"{name}: {effect}", Tone.Violet),
                EventKind.Death => ($"Побеждён враг: {name}", Tone.Green),
                EventKind.Ailment => ($"{name}: −{n} от состояний", Tone.Violet),
                EventKind.Harvest => ($"{name}: −{n} от Отсечения", Tone.Violet),
                EventKind.Explosion => ($"{name}: −{n} от взрыва", Tone.Gold),
                EventKind.Execution => ($"{name}: казнь (−{n})", Tone.Gold),
                EventKind.Leech => ($"Лечение +{n}", Tone.Green),
                EventKind.Reflection => ($"{name}: −{n} от отражения", Tone.Teal),
                EventKind.EnemyMove when e.ExecutedMove == Move.Siphon => ($"{name} · Сглаз", Tone.Copper),
                EventKind.EnemyMove when e.ExecutedMove is { } executed =>
                    ($"{name} · {Intent.NameOf(executed)}" + (executed is Move.Aid or Move.Restore or Move.Cleanse
                        ? $" → {battle.Enemies[n].Name}" : ""), Tone.Copper),
                EventKind.Provoked => ($"Провокация: {name}", Tone.Red),
                EventKind.Marked => ($"Метка срыва: {name}", Tone.Gold),
                EventKind.MissedInterrupt => ($"{name}: метка срыва погасла без эффекта.", Tone.Dim),
                EventKind.ThirdPhase => ($"Третья фаза: {name}", Tone.Red),
                EventKind.Boost => ($"{name}: усиление на 2 такта.", Tone.Red),
                EventKind.Slowed => ($"{(e.Subject < 0 ? "Вы" : name)}: замедление −{n}%", Tone.Violet),
                EventKind.AidDrain => ($"{name} · помощь Вестника: мана −{n}", Tone.Red),
                EventKind.AidPower => ($"{name} · помощь Оракула: сила удара +25%", Tone.Red),
                EventKind.AllyCleanse => ($"{name} очищен от состояний.", Tone.Red),
                EventKind.TrialBarrier => ($"Добавка Литейщика · барьер −{n}", Tone.Red),
                EventKind.TrialFlask => ($"Добавка Садовницы · фляга −{n} заряд", Tone.Red),
                EventKind.TrialPower => ("Добавка Звездочёта · сила ×1,25", Tone.Red),
                EventKind.EnemyStrike => ($"{name} наносит вам {n} урона", Tone.Red),
                EventKind.Interrupted when e.InterruptedMove is { } move =>
                    ($"{name}: приём «{Intent.NameOf(move)}» сорван.", Tone.Teal),
                EventKind.EnemyBlocked => ($"{name} блокирует", Tone.Dim),
                EventKind.EnemyHeal => ($"{name}: лечение +{n}", Tone.Red),
                EventKind.Enrage => ($"Вторая фаза: {name} · +25% силы", Tone.Red),
                EventKind.Inherit => ($"{name} наследует эффект: {effect}", Tone.Red),
                EventKind.Resonance => ("Резонанс: −50% урона совпавшего типа.", Tone.Red),
                EventKind.Barrier => ($"Барьер +{n}", Tone.Teal),
                EventKind.Wound => ($"На вас: {effect}", Tone.Red),
                EventKind.WoundDamage => ($"Ваши раны: −{n}", Tone.Red),
                EventKind.Wave => ($"Волна Пролома: −{n}", Tone.Red),
                EventKind.WaveStopped => ("Волна погашена.", Tone.Teal),
                EventKind.Recharge => ("Фляга: +1 заряд", Tone.Green),
                EventKind.Guard => ("Вы встали в защиту.", Tone.Teal),
                EventKind.Reaction => ($"Реакция: {Skill.Get(e.Skill).Name} (−{n} м.)", Tone.Teal),
                EventKind.ReactionMissed => ($"Реакция: {Skill.Get(e.Skill).Name} требует {n} м.", Tone.Red),
                EventKind.Flask => (n > 0 ? $"Фляга: +{n} здоровья" : "Выпит заряд фляги.", Tone.Green),
                EventKind.Cleanse => ($"Снято состояний: {n}", Tone.Green),
                EventKind.Purge => ($"{name} · Чистильщик: снято ран с отряда — {n}", Tone.Red),
                EventKind.Antidote => ($"Противоядие: израсходовано доз яда — {n}", Tone.Teal),
                EventKind.Mana => ($"Мана +{n}", Tone.Blue),
                EventKind.DrainMana => (battle.Tactical ? $"{name}: мана −{n}" : $"Затмение: мана −{n}", Tone.Red),
                EventKind.Forget => ($"Забвение: шкала класса −{n}", Tone.Red),
                EventKind.Empowered => ($"Усиление класса · {n} х.", Tone.Gold),
                EventKind.Extinguish => ($"{name}: поджог погашен", Tone.Teal),
                EventKind.WoundSpent or EventKind.CopiedPoison => (Exchange(e, name), Tone.Teal),
                EventKind.Extend when e.Status == Status.Burn => (Exchange(e, name), Tone.Teal),
                EventKind.Extend => ($"{name}: продлено состояний: {n}", Tone.Violet),
                EventKind.Prayer => (e.Prayer switch
                {
                    Prayer.Protection => $"Молитва о защите · барьер +{n}",
                    Prayer.Cleansing => $"Молитва об очищении сняла яд, кровь и поджог. Всего снято ран — {n}.",
                    Prayer.Respite => "Молитва о передышке · фляга +1",
                    Prayer.Return => "Молитва о возврате вернула к выбору боя.",
                    _ => throw new ArgumentOutOfRangeException(nameof(events))
                }, Tone.Violet),
                EventKind.Collapse => ("Свод обрушился. Вы погребены под камнями.", Tone.Red),
                _ => throw new ArgumentOutOfRangeException(nameof(events))
            };
            panel.Add(text, color);
        }
    }

    public static void EnemyDetails(Panel panel, Enemy enemy, Battle battle, Defense defense)
    {
        var wounds = battle.Wounds;
        panel.Title(enemy.Name + (enemy.Boss ? $"  ·  Фаза {TacticalInfo.Phase(enemy)}" : ""));
        if (enemy.Catalyst != Catalyst.None && enemy.Alive)
        {
            var aura = Bestiary.Aura(enemy.Catalyst);
            panel.Add($"Аура · {aura.Name}. {aura.Effect}", Tone.Gold);
        }
        if (battle.Tactical)
            TacticalInfo.EnemyDetails(panel, battle, enemy);
        else
        {
            var intent = Intent.Read(enemy, wounds);
            string attack = intent.Power == 0 ? "поглотит 65% урона от ударов"
                : $"{intent.Damage(defense, wounds)} урона ({Labels.Damage(intent.Type)})";
            panel.Add($"{intent.Name}: {attack}", Tone.Red);
            if (enemy.Boss) GuardianMoves.Describe(panel, enemy, battle);
            if (battle.Room.Hunt?.Kind == enemy.Kind)
            {
                var moves = Enumerable.Range(0, enemy.Pattern.Length)
                    .Select(i => Intent.NameOf(enemy.Pattern[(enemy.Step + i) % enemy.Pattern.Length]));
                panel.Add("По кругу: " + string.Join(" → ", moves), Tone.Copper);
            }
            if (intent.Effect is { } effect) panel.Add($"Наложит: {Labels.StatusName(effect)}", Tone.Red);
        }
        if (enemy.Inherited is { } inherited)
            panel.Add($"Наследие: каждый удар накладывает {Labels.StatusName(inherited)}.", Tone.Red);
        else if (battle.Room.TwinGate && enemy.Type.Legacy is { } legacy)
            panel.Add($"При гибели передаст напарнику: {Labels.StatusName(legacy)}.", Tone.Violet);
        if (enemy.Resonance is { } type) panel.Add($"Резонанс: {Labels.Damage(type)} −50% от ударов.", Tone.Red);
        if (enemy.Stoked) panel.Add("Горн раскалён: +40% силы.", Tone.Red);
        if (enemy.Type.Warning != null)
            panel.Add(battle.Tactical && enemy.Kind == EnemyKind.Keeper
                ? "Защита от Тисков или Молота раскалывает его броню на 2 такта." : enemy.Type.Warning);
        if (enemy.Trait != Trait.None)
        {
            var trait = Bestiary.TraitInfo(enemy.Trait);
            panel.Add($"{trait.Name} · {trait.Effect}", Tone.Violet);
        }
        panel.Hint($"Жизнь {enemy.Health}/{enemy.MaxHealth} · Броня {enemy.Defense.Armor}");
        panel.Hint($"Магия {enemy.Defense.Magic}% · Хаос {enemy.Defense.Chaos}%");
        Statuses(panel, enemy.Effects, enemy.Defense, battle);
    }

    private static void Statuses(Panel panel, Effects effects, Defense defense, Battle battle)
    {
        foreach (var effect in effects.Active)
        {
            string period = battle.Tactical ? "такт" : "ход";
            string amount = effect.Kind switch
            {
                Status.Fracture => "броня ÷3",
                Status.Shock => "входящий урон ×1,3",
                _ => $"−{effects.DamagePerTurn(effect, defense)}/{period}"
            };
            string duration = TacticalInfo.Duration(effect, battle.Tactical ? battle.Time : null);
            panel.Add($"  {Labels.StatusName(effect.Kind)} · {amount} · {duration}", Tone.Violet);
            if (effect.Damaging && battle.Tactical)
                panel.Hint($"  До урона {TacticalInfo.Time(effect.NextAt - battle.Time)} т.");
        }
    }

    public static Panel Inspect(Battle battle, int target, HeroStats stats, bool immune = false)
    {
        var defense = stats.Defense;
        var panel = new Panel();
        if (battle.NextWave is int round)
        {
            if (battle.Tactical)
            {
                panel.Title($"До волны {TacticalInfo.Time(round * Initiative.Tick - battle.Time)} т.");
                panel.Add($"В конце такта {round} волна снимет {Crossing.WavePercent}% максимума жизни. Помогут барьер, действующая защита или успешный срыв в этом такте.");
            }
            else
            {
                panel.Title($"Волна Пролома · ход {round}");
                panel.Add($"После врагов: {Crossing.WavePercent}% максимума жизни. Барьер поглощает урон. Защита, срыв или победа гасят волну.");
            }
        }
        EnemyDetails(panel, battle.Enemies[target], battle, defense);
        panel.Space();
        panel.Title("Ваша защита");
        if (battle.Tactical) TacticalInfo.HeroDetails(panel, battle, stats, immune);
        panel.Add($"Броня {defense.Armor} · Магия {defense.Magic}% · Хаос {defense.Chaos}%");
        Statuses(panel, battle.Wounds, defense, battle);
        foreach (var hazard in battle.Room.Hazards)
        {
            var node = Dungeon.Describe(hazard);
            panel.Add($"◆ {node.Name} · {node.Effect}", Tone.Red);
        }
        return panel;
    }
}

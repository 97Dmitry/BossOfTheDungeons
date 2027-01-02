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
        EventKind.WoundSpent when e.Status == Status.Burn => $"поджог −1 т. → барьер +{e.Amount} · {name}",
        EventKind.WoundSpent => $"−2 дозы яда → мана +{e.Amount} · {name}: первый удар сквозь блок",
        EventKind.CopiedPoison => $"Парные клыки: {name} · яд на {e.Amount} т.",
        EventKind.Extend => $"Кольцо углей: {name} · поджог +1 т.",
        _ => throw new ArgumentOutOfRangeException(nameof(e))
    };

    public static void Opening(Panel panel, Battle opening)
    {
        if (opening.OpeningEvents.Count == 0) return;
        panel.Title("До первого хода героя");
        Append(panel, opening, opening.OpeningEvents);
    }

    public static void Review(Menu menu, Battle opening, IReadOnlyList<PlayedTurn> turns)
    {
        var panel = new Panel();
        Opening(panel, opening);
        if (turns.Count == 0)
        {
            menu.Show("До первого хода", panel);
            return;
        }
        var options = turns.Select(t => new Option(Labels.ActionName(t.Command), $"Такт {t.Before.Round}")).ToArray();
        menu.Choose(new Page("Разбор боя", options, i =>
        {
            var log = new Panel();
            if (i == 0) log.AddRange(panel);
            log.Title(Labels.ActionName(turns[i].Command));
            Append(log, turns[i].Result);
            return log;
        }), turns.Count - 1);
    }

    public static void Append(Panel panel, Forecast turn)
    {
        panel.AddRange(HitReport.Solo(turn.Next, turn.Events));
        Append(panel, turn.Next, turn.Events);
    }

    // A named entry explains the immediately preceding gain. The hit itself still shows the total.
    private static bool ExplainedBy(BattleEvent entry, BattleEvent next)
    {
        if (next.Kind != EventKind.PathEffect || entry.Owner != next.Owner) return false;
        var bonus = PathTalents.Bonus(next.Source);
        return entry.Kind switch
        {
            EventKind.Mana when entry.Amount == next.Amount =>
                next.Source is Discipline.Relief or Discipline.LightningRod || bonus == PathBonus.Mana,
            EventKind.Barrier => bonus == PathBonus.Ward && entry.Amount == next.Amount,
            EventKind.Leech => bonus is PathBonus.Heal or PathBonus.Leech && entry.Amount == next.Amount,
            EventKind.Slowed => bonus == PathBonus.Slow && entry.Subject == next.Subject,
            EventKind.Afflicted => entry.Subject == next.Subject &&
                bonus is PathBonus.Bleed or PathBonus.Burn or PathBonus.Poison or PathBonus.Shock or PathBonus.Fracture,
            _ => false
        };
    }

    internal static IEnumerable<T> Entries<T>(IEnumerable<T> events, Func<T, BattleEvent> read)
    {
        using var cursor = events.GetEnumerator();
        if (!cursor.MoveNext()) yield break;
        var current = cursor.Current;
        while (cursor.MoveNext())
        {
            var e = read(current);
            if (!ExplainedBy(e, read(cursor.Current))) yield return current;
            current = cursor.Current;
        }
        yield return current;
    }

    public static void Append(Panel panel, Battle battle, IEnumerable<BattleEvent> events)
    {
        foreach (var e in Entries(events, entry => entry))
        {
            var name = e.Subject < 0 ? "" : battle.Enemies[e.Subject].Name;
            string effect = e.Status is { } status ? Labels.StatusName(status) : "";
            string crit = e.Critical ? " · крит!" : "";
            int n = e.Amount;
            var (text, color) = e.Kind switch
            {
                EventKind.Strike => ($"{name}: −{n}{crit}", e.Critical ? Tone.Gold : Tone.Paper),
                EventKind.Discharge when e.Status is { } spent =>
                    ($"{name} · {WoundSpending.Describe(spent, n, e.Remaining)}", Tone.Ember),
                EventKind.Afflicted => ($"{name}: {effect}", Tone.Violet),
                EventKind.Death => ($"Побеждён враг: {name}", Tone.Green),
                EventKind.Ailment => ($"{name}: −{n} от ран", Tone.Violet),
                EventKind.Harvest => ($"{name}: −{n} от сбора ран", Tone.Violet),
                EventKind.Explosion => ($"{name}: −{n} от взрыва", Tone.Gold),
                EventKind.Execution => ($"{name}: казнь (−{n})", Tone.Gold),
                EventKind.Leech => ($"Лечение +{n}", Tone.Green),
                EventKind.PathEffect => ($"{name} · {PathEffectText.Describe(e.Source, n, e.Status)}", Tone.Teal),
                EventKind.Reflection => ($"{name}: −{n} от отражения", Tone.Teal),
                EventKind.EnemyMove when e.ExecutedMove == Move.Siphon => ($"{name} · Сглаз", Tone.Copper),
                EventKind.EnemyMove when e.ExecutedMove is { } executed =>
                    ($"{name} · {Intent.NameOf(executed)}" + (executed is Move.Aid or Move.Restore or Move.Cleanse
                        ? $" → {battle.Enemies[n].Name}" : ""), Tone.Copper),
                EventKind.Provoked => ($"Провокация: {name}", Tone.Red),
                EventKind.Marked => ($"Метка срыва: {name}", Tone.Gold),
                EventKind.MissedInterrupt => ($"{name}: метка исчезла. Приём не был тяжёлым.", Tone.Dim),
                EventKind.ThirdPhase => ($"Третья фаза: {name}", Tone.Red),
                EventKind.Boost => ($"{name} · усиление на 2 такта · «{Intent.NameOf(battle.Enemies[e.Subject].Kind == EnemyKind.Kiln ? Move.Flare : Move.Toll)}» ×1,25", Tone.Red),
                EventKind.Slowed => ($"{(e.Subject < 0 ? "Вы" : name)}: замедление −{n}%", Tone.Violet),
                EventKind.AidDrain => ($"{name} · помощь Вестника · ваша мана −{n}", Tone.Red),
                EventKind.AidPower => ($"{name} · помощь Оракула: сила удара +25%", Tone.Red),
                EventKind.AllyCleanse => ($"{name} · все состояния и замедления сняты.", Tone.Red),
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
                EventKind.Resonance => ("Резонанс · урон совпавшего типа уменьшился вдвое.", Tone.Red),
                EventKind.Barrier => ($"Барьер +{n}", Tone.Teal),
                EventKind.Wound => ($"На вас: {effect}", Tone.Red),
                EventKind.WoundDamage => ($"Ваши раны: −{n}", Tone.Red),
                EventKind.Wave => ($"Волна Пролома: −{n}", Tone.Red),
                EventKind.WaveStopped => ("Волна погашена.", Tone.Teal),
                EventKind.Recharge => ("Фляга: +1 заряд", Tone.Green),
                EventKind.Guard => ("Вы защищаетесь.", Tone.Teal),
                EventKind.Reaction => ($"Реакция: {Skill.Get(e.Skill).Name} (−{n} м.)", Tone.Teal),
                EventKind.ReactionMissed => ($"Реакция «{Skill.Get(e.Skill).Name}» не сработала. Нужно {n} м.", Tone.Red),
                EventKind.Flask => (n > 0 ? $"Фляга · жизнь +{n}" : "Вы выпили из фляги.", Tone.Green),
                EventKind.Cleanse => ($"Снято состояний: {n}", Tone.Green),
                EventKind.Purge => ($"{name} · Чистильщик · у врагов снято ран — {n}", Tone.Red),
                EventKind.Antidote => ($"Противоядие · доз яда потрачено — {n}", Tone.Teal),
                EventKind.Mana => ($"Мана +{n}", Tone.Blue),
                EventKind.DrainMana => ($"{name} · ваша мана −{n}", Tone.Red),
                EventKind.Forget => ($"Забвение: шкала класса −{n}", Tone.Red),
                EventKind.Empowered => ($"Усиление класса · {n} х.", Tone.Gold),
                EventKind.Extinguish => ($"{name}: поджог погашен", Tone.Teal),
                EventKind.WoundSpent or EventKind.CopiedPoison => (Exchange(e, name), Tone.Teal),
                EventKind.Extend when e.Status == Status.Burn => (Exchange(e, name), Tone.Teal),
                EventKind.Extend => ($"{name} · продлено состояний — {n}", Tone.Violet),
                EventKind.Prayer => (e.Prayer switch
                {
                    Prayer.Protection => $"Молитва о защите · барьер +{n}",
                    Prayer.Cleansing => $"Молитва об очищении сняла яд, кровотечение и поджог. Всего снято ран — {n}.",
                    Prayer.Respite => "Молитва о передышке · фляга +1",
                    Prayer.Return => "Молитва о возврате · вы снова можете выбрать бой.",
                    _ => throw new ArgumentOutOfRangeException(nameof(events))
                }, Tone.Violet),
                EventKind.Collapse => ("Свод обрушился. Вы погребены под камнями.", Tone.Red),
                _ => throw new ArgumentOutOfRangeException(nameof(events))
            };
            panel.Add(text, color);
            if (e is { Kind: EventKind.Discharge, Spent: [var wound], Owner: null })
                panel.Hint($"Сила раны {wound.Power} · учтено {Math.Min(wound.Turns, 2)} из {wound.Turns} т.");
        }
    }

    public static void EnemyDetails(Panel panel, Enemy enemy, Battle battle)
    {
        panel.Title(enemy.Name + (enemy.Boss ? $"  ·  Фаза {TacticalInfo.Phase(enemy)}" : ""));
        if (enemy.Catalyst != Catalyst.None && enemy.Alive)
        {
            var aura = Bestiary.Aura(enemy.Catalyst);
            panel.Add($"Аура · {aura.Name}. {aura.Effect}", Tone.Gold);
        }
        TacticalInfo.EnemyDetails(panel, battle, enemy);
        if (enemy.Inherited is { } inherited)
            panel.Add($"Наследие · каждый удар без вашей защиты накладывает эффект «{Labels.StatusName(inherited)}».", Tone.Red);
        else if (battle.Room.TwinGate && enemy.Type.Legacy is { } legacy)
            panel.Add($"При гибели передаст напарнику эффект «{Labels.StatusName(legacy)}».", Tone.Violet);
        if (enemy.Resonance is { } type) panel.Add($"Резонанс: {Labels.Damage(type)} −50% от ударов.", Tone.Red);
        if (enemy.Stoked) panel.Add("Горн раскалён: +40% силы.", Tone.Red);
        if (enemy.Type.Warning != null) panel.Add(enemy.Type.Warning);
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
            string amount = effect.Kind switch
            {
                Status.Fracture => "броня ÷3",
                Status.Shock => "входящий урон ×1,3",
                _ => $"−{effects.DamagePerTurn(effect, defense)}/такт"
            };
            string duration = TacticalInfo.Duration(effect, battle.Time);
            panel.Add($"  {Labels.StatusName(effect.Kind)} · {amount} · {duration}", Tone.Violet);
            if (effect.Damaging)
                panel.Hint($"  До урона {TacticalInfo.Time(effect.NextAt - battle.Time)} т.");
        }
    }

    public static Panel Inspect(Battle battle, int target, HeroStats stats, bool immune = false)
    {
        var defense = stats.Defense;
        var panel = new Panel();
        if (battle.NextWave is int round)
        {
            panel.Title($"До волны {TacticalInfo.Time(round * Initiative.Tick - battle.Time)} т.");
            panel.Add($"В конце такта {round} волна нанесёт урон в размере {Crossing.WavePercent}% от максимума жизни. Барьер поглощает урон. Активная защита или успешный срыв в этом такте гасят волну.");
        }
        EnemyDetails(panel, battle.Enemies[target], battle);
        panel.Space();
        panel.Title("Ваша защита");
        TacticalInfo.HeroDetails(panel, battle, stats, immune);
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

namespace BossOfTheDungeons.Presentation.Parties;

// The caller supplies one local choice. Everyone can inspect the same field and the last
// resolved events, but no other seat gets that choice or the result of its private preview.
internal static class PartyBattleView
{
    public static Page Build(PartyBattle battle, int viewer, PartyCommand? selection = null, bool recording = false)
    {
        var member = battle.Members[viewer];
        var options = new List<Option>();
        var pages = new List<Panel>();
        bool ownTurn = !battle.Over && battle.ActiveSeat == viewer;
        if (ownTurn && selection is { } order && order.Seat == viewer)
        {
            var forecast = battle.Preview(order);
            var name = Labels.ActionName(order.Action);
            string value = forecast is { ManaCost: > 0 } ? $"−{forecast.ManaCost} м." : "";
            options.Add(new Option(name, value, Tone.Gold, forecast == null ? battle.Blocked(order) : null));
            pages.Add(Preview(battle, order, forecast));
        }

        void Inspect(string label, string value, Panel info)
        {
            options.Add(new Option(label, value, Tone.Teal, "Просмотр · " + label, "·"));
            pages.Add(info);
        }

        var field = new Panel();
        if (member.NextWave is int wave) field.Add($"Следующая волна · такт {wave}", Tone.Ember);
        field.Hint($"Обвал в конце такта {Battle.RoundLimit}");
        PrayerScreen.Status(field, battle.Prayer, battle.PrayerTriggered, battle.Over, battle.PrayerPayer);
        Inspect("Поле", Labels.Encounter(battle.Room), field);
        var log = new Panel();
        Events(log, battle, battle.Events);
        if (log.Count == 0) log.Hint("Пока нет событий.");
        Inspect("Журнал", "", log);

        for (int i = 0; i < battle.Heroes.Count; i++)
        {
            var ally = battle.Members[i];
            string life = ally.Life == 0 ? "пал" : $"Ж {ally.Life} Б {ally.Barrier} М {ally.Mana}";
            field.Add($"Герой {i + 1} · {life}", Tone.Teal);
            if (ally.Provoker is int foe) field.Add($"  Провокатор · Враг {foe + 1}", Tone.Red);
            Inspect(Labels.PartyHero(i, battle.Heroes[i]), ally.Life == 0 ? "пал" : $"Ж {ally.Life}", Hero(battle, i));
        }
        for (int i = 0; i < battle.Enemies.Count; i++)
        {
            var enemy = battle.Enemies[i];
            string life = enemy.Alive ? $"Ж {enemy.Health}" : "пал";
            field.Add($"Враг {i + 1} · {enemy.Name} · {life}", Tone.Copper);
            var details = new Panel { { $"Враг {i + 1} · {enemy.Name} · {enemy.Health}/{enemy.MaxHealth}", Tone.Copper } };
            if (battle.ProvokerOf(i) is int source)
            {
                field.Add($"  Провокатор · Герой {source + 1}", Tone.Teal);
                details.Add($"Провокатор · Герой {source + 1} · одно действие", Tone.Teal);
            }
            foreach (var effect in enemy.Effects.Active) Dose(details, effect);
            if (enemy.Alive) TacticalInfo.EnemyDetails(details, member, enemy);
            Inspect($"Враг {i + 1} {enemy.Name}", life, details);
        }
        string title = battle is { Prayer: Prayer.Return, PrayerTriggered: true } ? "Возврат отряда"
            : battle.Over ? battle.Won ? "Победа отряда" : "Поражение отряда"
            : battle.ActiveSeat is int seat ? $"Ход · {Labels.PartyHero(seat, battle.Heroes[seat])}" : "Бой отряда";
        string perspective = !recording ? "Вы" : selection == null ? "Запись" : "Прогноз";
        string actor = $"{perspective} · Герой {viewer + 1}";
        string clock = $"{TacticalInfo.Time(battle.Time)} · Такт {battle.Round}";
        return new Page(title, options, i => pages[i])
        {
            Header = new Panel
            {
                { $"{actor}   Время {clock}", Tone.Paper, $"{actor} · {clock}" },
                { $"Общий срыв · {(member.InterruptSpent ? "потрачен" : "доступен")}", Tone.Copper }
            },
            Footer = ownTurn ? null : "↑↓ просмотр   [ ] текст   Esc назад"
        };
    }

    internal static Panel Hero(PartyBattle battle, int seat)
    {
        var member = battle.Members[seat];
        var hero = battle.Heroes[seat];
        var stats = battle.StatsFor(seat);
        var panel = new Panel
        {
            { $"{Labels.PartyHero(seat, hero)} · {Labels.Class(hero.Class)}", Tone.Teal },
            $"Жизнь {member.Life}/{stats.Life} · Барьер {member.Barrier}",
            $"Мана {member.Mana}/{stats.Mana} · Фляга {member.Flasks}",
            $"Набор {hero.ActiveSet.Number} · {Auras.Describe(stats.Aura).Name}",
            string.Join(" · ", hero.Skills.Select(id => Skill.Get(id).Name))
        };
        if (member.Raised) panel.Hint("В этом бою героя уже подняли Искрой.");
        if (hero.Resurrections > 0) panel.Hint($"Воскрешений с Печатью · {hero.Resurrections}");
        if (member.Life == 0)
        {
            if (battle.Over) panel.Add("Пал.", Tone.Red);
            else if (!member.Raised && hero.Alive &&
                battle.ActiveSeat is int actor && battle.Heroes[actor].Count(Rescue.Spark) > 0)
                panel.Add($"Герой {actor + 1} может поднять союзника Искрой. Жизнь после подъёма · {Math.Max(1, stats.Life / 4)}.", Tone.Green);
            else panel.Add("Герой пал. Между боями его можно воскресить Печатью.", Tone.Red);
            return panel;
        }
        if (member.Provoker is int foe) panel.Add($"Провокатор · Враг {foe + 1}", Tone.Red);
        if (battle.ShoutCooldown(seat) > 0) panel.Hint("Окрик вернётся через один ход.");
        if (member.Guarded) panel.Add("Под защитой", Tone.Green);
        var rhythm = Rhythm.For(hero.Class);
        panel.Add($"{rhythm.Resource} · {member.Charge}/{rhythm.Limit}");
        if (member.BuffTurns > 0) panel.Add($"Усиление · {member.BuffTurns} х.", Tone.Gold);
        if (member.LastAttack is { } last && member.LastTarget is int target)
            panel.Add($"Последняя атака · {Skill.Get(last).Name} → Враг {target + 1}");
        if (member.Wounds.Active.Count > 0) panel.Add(Labels.Effects(member.Wounds, battle.Time), Tone.Red);
        TacticalInfo.HeroDetails(panel, member, stats, hero.Has(Discipline.Providence));
        return panel;
    }

    internal static Panel Preview(PartyBattle battle, PartyCommand order, PartyForecast? turn)
    {
        var (seat, action) = order;
        var panel = new Panel();
        int i = action.Target;
        bool aid = action.Skill is SkillId.Bandage or SkillId.Cover;
        if (aid && (uint)i < battle.Heroes.Count)
            panel.Title($"Цель · {Labels.PartyHero(i, battle.Heroes[i])}");
        else if (action.TargetsEnemy() && (uint)i < battle.Enemies.Count)
            panel.Title($"Цель · Враг {i + 1} {battle.Enemies[i].Name}");
        if (turn == null) return panel;

        var result = turn.Next.Members[seat];
        if (turn.ManaCost > 0) panel.Add($"Расход маны · {turn.ManaCost} · останется {result.Mana}", Tone.Blue);
        else panel.Add($"Мана · {battle.Members[seat].Mana} → {result.Mana}", Tone.Blue);
        if (action.TargetsEnemy())
        {
            var hero = battle.Heroes[seat];
            var plan = SkillPlan.Build(hero, battle.StatsFor(seat), action.Skill);
            if (plan.LifeCost > 0) panel.Add($"Кровная цена · {plan.LifeCost} жизни", Tone.Red);
            if (!Skill.IsPartyOnly(action.Skill)) panel.Hint(plan.TargetDescription);
        }
        if (aid)
        {
            var before = battle.Members[i];
            var after = turn.Next.Members[i];
            panel.Add(action.Skill == SkillId.Bandage
                ? $"Жизнь +{after.Life - before.Life} · {before.Life} → {after.Life}"
                : $"Барьер +{after.Barrier - before.Barrier} · {before.Barrier} → {after.Barrier}", Tone.Green);
        }
        else
        {
            if (action.Kind == ActionKind.Guard &&
                PathEffectText.OnGuard(battle.Heroes[seat], battle.StatsFor(seat).HasShield, party: true) is { } condition)
                panel.Add(condition, Tone.Teal);
            Events(panel, turn.Next, turn.Events);
            for (int n = 0; n < battle.Enemies.Count; n++)
                if (battle.Enemies[n].Health != turn.Next.Enemies[n].Health)
                    panel.Add($"Враг {n + 1} · жизнь {battle.Enemies[n].Health} → {turn.Next.Enemies[n].Health}", Tone.Copper);
        }
        if (Skill.IsPartyOnly(action.Skill)) panel.Hint(Skill.Get(action.Skill).Description);
        panel.Hint($"Герой {seat + 1} · жизнь {result.Life} · барьер {result.Barrier} · фляга {result.Flasks}");
        return panel;
    }

    internal static void Events(Panel panel, PartyBattle battle, IReadOnlyList<PartyEvent> events)
    {
        panel.AddRange(HitReport.Party(battle, events));
        foreach (var (time, seat, e) in BattleLog.Entries(events, entry => entry.Event))
        {
            string at = TacticalInfo.Time(time);
            string hero = $"Герой {seat + 1}";
            string foe = $"Враг {e.Subject + 1}";
            if (e.Skill is SkillId.Bandage or SkillId.Cover)
            {
                panel.Add($"{at} · Герой {e.Owner + 1} → {hero}", Tone.Teal);
                panel.Add($"{Skill.Get(e.Skill).Name} · {(e.Skill == SkillId.Bandage ? "жизнь" : "барьер")} +{e.Amount}", Tone.Green);
            }
            else if (e.Kind == EventKind.Antidote)
                panel.Add($"{at} · {hero} · Противоядие · снято доз яда с цели «{battle.Enemies[e.Subject].Name}» — {e.Amount}", Tone.Teal);
            else if (e.Kind == EventKind.PathEffect)
            {
                string who = e.ProtectedSeat is int ally ? $"{hero} прикрывает героя {ally + 1}" : hero;
                panel.Add($"{at} · {who} · {foe} · {PathEffectText.Describe(e.Source, e.Amount, e.Status)}", Tone.Teal);
            }
            else if (e.Kind == EventKind.Braced)
                panel.Add($"{at} · Щит к щиту · {battle.Heroes[seat].Name} и {battle.Heroes[e.Subject].Name} · по {e.Amount} м.", Tone.Teal);
            else if (e.Kind == EventKind.Revived)
                panel.Add($"{at} · Герой {e.Owner + 1} → {hero} · Искра жизни +{e.Amount}", Tone.Green);
            else if (e.Kind == EventKind.Provoked)
            {
                string source = e.Owner == null ? $"{foe} → {hero}" : $"{hero} → {foe}";
                panel.Add($"{at} · Провокация · {source}", Tone.Gold);
            }
            else if (e.Kind == EventKind.EnemyStrike)
                panel.Add($"{at} · {foe} → {hero} · урон {e.Amount}", Tone.Red);
            else if (e.Kind == EventKind.EnemyMove && e.ExecutedMove is { } move)
            {
                string to = move switch
                {
                    Move.Aid or Move.Restore or Move.Cleanse => $" → Враг {e.Amount + 1}",
                    Move.Block => "",
                    _ => $" → {hero}"
                };
                panel.Add($"{at} · {foe}{to} · {Intent.NameOf(move)}", Tone.Copper);
            }
            else
            {
                BattleLog.Append(panel, battle.Members[seat], [e]);
                string skill = e.Kind == EventKind.WoundSpent ? Skill.Get(e.Skill).Name + " · " : "";
                string who = e.Kind switch
                {
                    EventKind.EnemyHeal or EventKind.EnemyBlocked or EventKind.AllyCleanse or EventKind.Boost
                        or EventKind.ThirdPhase or EventKind.Enrage => foe,
                    EventKind.Strike or EventKind.Discharge or EventKind.Ailment or EventKind.Execution or EventKind.Death or EventKind.Harvest
                        or EventKind.WoundSpent or EventKind.CopiedPoison or EventKind.Afflicted => $"{hero} → {foe}",
                    _ => hero
                };
                panel[^1] = panel[^1] with { Text = $"{at} · {who} · {skill}{panel[^1].Text}" };
            }
            if (e.Spent.Count > 0) panel.Hint("Потраченные состояния");
            foreach (var effect in e.Spent) Dose(panel, effect);
        }
    }

    private static void Dose(Panel panel, Effect effect)
    {
        string owner = effect.Owner is int seat ? $"Герой {seat + 1}" : "источник не указан";
        panel.Add($"{Labels.StatusName(effect.Kind)} #{effect.Id} · {owner} · сила {effect.Power} × {effect.Turns} т.", Tone.Violet);
    }
}

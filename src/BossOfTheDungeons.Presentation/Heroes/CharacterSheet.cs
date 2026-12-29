namespace BossOfTheDungeons.Presentation.Heroes;

// The same read-only panels describe the current character and an earlier build.
internal static class CharacterSheet
{
    public static Panel Profile(Character hero)
    {
        var stats = hero.Stats();
        var rhythm = Rhythm.For(hero.Class);
        string xp = hero.Level < Character.LevelCap ? $"{hero.Experience}/{hero.NextLevel}" : "максимум";
        var panel = new Panel
        {
            { Labels.Identity(hero), Tone.Gold },
            $"Опыт {xp} · Очки {hero.Points}",
            $"Сила {stats.Strength} · Ловкость {stats.Dexterity} · Интеллект {stats.Intelligence}",
            "",
            { "Защита", Tone.Teal },
            $"Жизнь {hero.Health}/{stats.Life} · Барьер {stats.Barrier} · Броня {stats.Defense.Armor}",
            $"Сопротивления: магия {stats.Defense.Magic}% · хаос {stats.Defense.Chaos}%",
            hero.Rules.NoFlask ? "Без фляги · пить нельзя" : $"Фляга ×{hero.Flasks} · {Infusions.Describe(hero.Infusion).Name}",
            hero.Rules.NoFlask ? "Другие способы лечения доступны." : Labels.Flask(hero, hero.Infusion),
            "",
            { "Нападение", Tone.Teal },
            $"Сила умений {stats.Power} · Мана {stats.Mana} (+{hero.ManaGain})",
            $"{Auras.Describe(hero.ActiveSet.Aura).Name} · Резерв {stats.ReservedMana}",
            $"{rhythm.Resource} → {rhythm.Name}: {rhythm.Builds}",
            rhythm.Effect,
            $"Крит {stats.CriticalChance}% · Множитель {stats.CriticalMultiplier}%",
            $"Удары {stats.HitBonus:+0;-0;0}% · Состояния {stats.DotBonus:+0;-0;0}%"
        };
        if (hero.Tactical)
        {
            panel.Add($"Инициатива {TacticalInfo.Speed(stats.Initiative)} · Защита от замедления {stats.SlowResistance}%", Tone.Teal);
            if (hero.Has(Talent.BarrierStride))
                panel.Hint($"Без барьера {TacticalInfo.Speed(stats.InitiativeAt(0))} · С барьером {TacticalInfo.Speed(stats.InitiativeAt(1))}");
        }
        if (hero.ResistancePenalty > 0)
            panel.Add($"Печати хранителей: −{hero.ResistancePenalty} п. п. к обоим сопротивлениям (уже учтено).", Tone.Red);
        if (hero.Path != Ascendancy.None)
        {
            panel.Space();
            var path = Talents.Describe(hero.Path);
            panel.Add($"{path.Name} · {path.Effect}", Tone.Violet);
            PathScreen.Append(panel, hero, true);
        }
        foreach (var rune in hero.Inventory.Equipped.Values.Select(i => i.Sigil).Distinct().Where(s => s != Sigil.None))
        {
            var rule = Sigils.Describe(rune);
            panel.Add($"{rule.Name} · {(stats.Has(rune) ? rule.Bonus : "Нужно: " + rule.Condition)}",
                stats.Has(rune) ? Tone.Green : Tone.Dim);
        }
        return panel;
    }

    public static Panel Skills(Character hero)
    {
        var panel = new Panel();
        var stats = hero.Stats();
        panel.Title(hero.CanSwitchSkills ? $"Умения и связи · {SkillSets.Name(hero.ActiveSet)}" : "Умения и связи");
        foreach (var skill in hero.Skills)
        {
            panel.Space();
            SkillInfo.Append(panel, hero, SkillPlan.Build(hero, stats, skill));
        }
        return panel;
    }

    public static Panel Learned(Character hero)
    {
        var panel = new Panel();
        panel.Title($"Изучено талантов: {hero.Learned.Count} · Свободно очков: {hero.Points}");
        foreach (var id in hero.Learned.Order())
        {
            var node = Talents.Describe(id);
            panel.Add($"{node.Name} · {node.Effect}", Talents.Rule(id).Keystone ? Tone.Gold : Tone.Paper);
            if (TalentScreen.Caution(hero, id) is { } caution) panel.Add($"↳ {caution}", Tone.Red);
        }
        return panel;
    }

    public static Panel Equipment(Character hero)
    {
        var panel = new Panel();
        var gear = hero.Inventory.Equipped;
        panel.Title($"Снаряжение · {gear.Count}/10");
        foreach (var slot in Enum.GetValues<Slot>())
        {
            if (!gear.TryGetValue(slot, out var item)) continue;
            panel.Space();
            panel.Hint(Labels.SlotName(slot));
            panel.AddRange(GearInfo.Describe(item));
        }
        return panel;
    }
}

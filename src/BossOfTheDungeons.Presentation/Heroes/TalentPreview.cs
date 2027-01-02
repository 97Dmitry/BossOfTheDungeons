namespace BossOfTheDungeons.Presentation.Heroes;

public static class TalentPreview
{
    public static bool CanSkipRoot(Character hero, TalentBranch branch) =>
        !hero.Has(branch.Root) && Talents.CanReach(branch.Junction, hero.Learned);

    public static (string First, string Second) NeighbourHint(Character hero, TalentBranch branch)
    {
        var neighbours = Talents.Neighbours(branch);
        string? Status(TalentBranch other)
        {
            if (hero.Has(other.Root) || hero.Has(other.Junction)) return "группа уже начата.";
            return CanSkipRoot(hero, other) ? "можно начать с узла 2." : null;
        }

        var left = Status(neighbours[0]);
        var right = Status(neighbours[1]);
        if (left == null && right == null) return ("Ключевой талант откроет", "второй узел у всех соседей.");
        const string locked = "нужен ключевой талант.";
        return ($"Слева {left ?? locked}", $"Справа {right ?? locked}");
    }

    // Use the same calculations as the detailed comparison, including the active skill set.
    public static string Describe(Character hero, Talent id)
    {
        var caution = Caution(hero, id);
        if (hero.PreviewLearning(id) is not { } candidate) return caution ?? "";
        var panel = new Panel();
        GearInfo.CompareBuild(panel, hero, candidate, hero.Stats(), candidate.Stats(), [.. hero.Inventory.Equipped.Values]);
        // The map shares its panel with the full price, restrictions and route.
        // Keep a warning and whole comparisons rather than cutting a value in half.
        const int limit = 210;
        string summary = caution ?? "";
        foreach (var line in panel)
        {
            string next = summary.Length == 0 ? line.Text : $"{summary} · {line.Text}";
            if (next.Length > limit - 2)
                return summary.Length > 0 ? summary + " …" : "";
            summary = next;
        }
        return summary;
    }

    public static string? Caution(Character hero, Discipline id) => id switch
    {
        Discipline.ShieldBash or Discipline.Pulse when hero.Has(Talent.IronWall) =>
            "Со щитом «Железная стена» уже даёт излом на 3 такта. Срок не увеличится.",
        Discipline.ShieldBash or Discipline.ShieldRim or Discipline.IronRim or Discipline.ShieldHook or Discipline.RingOut
            when !hero.Stats().HasShield => "Сейчас щит не надет.",
        Discipline.BloodOath or Discipline.BloodWedge or Discipline.PayInKind when !hero.Links.ContainsKey(Support.BloodPrice) =>
            "В этом наборе нет приёма с «Кровной ценой».",
        _ when PathTalents.RequiresReaction(id) && !hero.Links.Keys.Any(Skill.IsReaction) =>
            "В этом наборе нет реакций. Свяжите приём с «Дозором», «Искрой» или «Погоней».",
        _ when PathTalents.RequiresCriticalHit(id) && hero.Has(Talent.Meteor) =>
            "«Метеор» исключает критические удары. Талант не сработает.",
        _ => null
    };

    // Keep conditional talents available: the player can change skills and equipment in camp.
    public static string? Caution(Character hero, Talent id)
    {
        var stats = hero.Stats();
        bool CanApply(Status effect)
        {
            return hero.Skills.Prepend(SkillId.Basic).Any(skill =>
                SkillPlan.Build(hero, stats, skill).Inflicts(hero, critical: stats.CriticalChance > 0).Contains(effect));
        }

        return id switch
        {
            Talent.IronWall when hero.Has(Discipline.ShieldBash) =>
                "«Удар щитом» уже даёт тот же излом со щитом. Срок не увеличится.",
            Talent.IronWall when hero.Has(Discipline.Pulse) =>
                "«Сотрясение» уже даёт тот же излом даже без щита. Срок не увеличится.",
            Talent.LightStep when stats.HasShield => "Снимите щит, чтобы получить бонус.",
            Talent.BarrierStride when stats.Barrier == 0 => "Вы начинаете бой без барьера. Чтобы ускориться, получите барьер в бою.",
            Talent.LingeringChill when !hero.Skills.Any(skill => SkillPlan.Build(hero, stats, skill).SlowPercent > 0) =>
                "Добавьте «Замедление» или «Тяжёлый воздух» без «Жестокости».",
            Talent.Shieldcraft when hero.Has(Talent.Conduit) => "«Проводник» снижает броню до нуля. Щит не даст барьера.",
            Talent.Shieldcraft or Talent.ShieldLine or Talent.Buckler or Talent.IronWall when !stats.HasShield =>
                "Сейчас щит не надет.",
            Talent.Heavy or Talent.Haft or Talent.Counterweight or Talent.HeavyGuard or Talent.CrushArmor or
                Talent.Cleave or Talent.GiantSlayer when !stats.TwoHanded => "Сейчас нет двуручного оружия.",
            Talent.TwinBlades or Talent.Balance or Talent.PairedFangs or Talent.Parry or Talent.OpenVeins or
                Talent.TwinFocus or Talent.TwinDrain when !stats.DualWield =>
                "Сейчас не хватает второго клинка.",
            Talent.Conduit when hero.Has(Talent.Shieldcraft) => "«Щитовик» перестанет давать барьер.",
            Talent.Meteor when hero.Path == Ascendancy.Assassin => "Из-за «Метеора» способность Ассасина не сработает.",
            Talent.Meteor when hero.Has(Talent.Needle) || hero.Links.ContainsKey(Support.OnCritical) || hero.Wears(Relic.Rod) =>
                "Эффекты, зависящие от крита, перестанут срабатывать.",
            Talent.Needle or Talent.Precision or Talent.Ambush or Talent.ChargedEdge or Talent.Stiletto or
                Talent.QuickHands or Talent.CrushArmor when hero.Has(Talent.Meteor) =>
                "«Метеор» исключает критические удары.",
            Talent.Riposte when hero.Links.ContainsKey(Support.OnGuard) =>
                "Оставьте ману с прошлого хода, чтобы сработал «Дозор».",
            Talent.Shatter or Talent.FractureIgnition when !CanApply(Status.Fracture) =>
                "Ваши удары не накладывают излом. Попробуйте «Разлом».",
            Talent.Thirst when !CanApply(Status.Bleed) => "«Стальной удар» вызывает кровотечение.",
            Talent.Corrosion or Talent.Outbreak or Talent.VenomFocus when !CanApply(Status.Poison) =>
                "«Двойной удар» и «Споровый дождь» отравляют врагов.",
            Talent.Storm when !CanApply(Status.Shock) => "«Грозовая сеть» накладывает шок.",
            Talent.Pyre or Talent.Tinder when hero.Has(Talent.BurnToPoison) => "Поджог от попаданий заменён ядом.",
            Talent.Pyre or Talent.Tinder or Talent.MagicToFire or Talent.BurnToPoison
                when !CanApply(Status.Burn) && !hero.Has(Talent.FractureIgnition) =>
                "Добавьте поджог, например «Огнивом» или «Ожогом».",
            Talent.Rejoinder or Talent.ReflexFocus or Talent.ReflexDrain or Talent.ReflexWard or Talent.Preparation
                when !hero.Links.Keys.Any(Skill.IsReaction) => "В активном наборе нет реакций.",
            _ => null
        };
    }
}

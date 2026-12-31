using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Trading;

namespace BossOfTheDungeons.Desktop.Play;

internal static class Growth
{
    public static Sheet Hero(Campaign run)
    {
        var hero = run.Hero;
        var stats = hero.Stats();
        var refund = $"Вернуть очки талантов ({hero.Learned.Count}) за {hero.RefundCost} золота?";
        return new(Screen.Hero, hero.Name, [
            new("Характеристики", $"Сила {stats.Strength} · Ловкость {stats.Dexterity} · Интеллект {stats.Intelligence}. " +
                $"Мана {stats.Mana} · Барьер {stats.Barrier} · Инициатива {stats.Initiative:0.##}. " +
                $"Опыт {hero.Experience}/{hero.NextLevel} · Уровень {hero.Level}/{Character.LevelCap}."),
            new("Защита и урон", $"Броня {stats.Defense.Armor} · Защита от магии {stats.Defense.Magic}% · От хаоса {stats.Defense.Chaos}%. " +
                $"Сила умений {stats.Power} · Удары {stats.HitBonus:+0;−0;0}% · Состояния {stats.DotBonus:+0;−0;0}% · Шанс критического удара {stats.CriticalChance}%."),
            new("Снять вещь", $"Вещей на герое {hero.Inventory.Equipped.Count}. Перед ковкой уберите вещь в сумку.",
                hero.Inventory.Equipped.Count == 0 ? "Нет надетых вещей." : null, Open: () => EquipmentMenu.Equipped(hero)),
            new("Настой", Infusions.Describe(hero.Infusion).Effect, Open: () => InfusionMenu(run)),
            new("Изученные таланты", $"Очков вложено {hero.Learned.Count}.",
                hero.Learned.Count == 0 ? "Нет изученных талантов." : null,
                Open: () => new(Screen.Hero, "Таланты", hero.Learned.Order().Select(id =>
                    new Choice(Talents.Describe(id).Name, Talents.Describe(id).Effect)).ToArray())),
            new("Сбросить таланты", refund, hero.Learned.Count == 0 ? "Нет вложенных очков." :
                EquipmentMenu.Shortfall(hero.Gold, hero.RefundCost), new Decision.Refund(), Confirmation: refund)
        ]);
    }

    private static Sheet InfusionMenu(Campaign run) =>
        new(Screen.Hero, "Настой", Enum.GetValues<Infusion>().Select(infusion =>
        {
            var node = Infusions.Describe(infusion);
            int unlock = Infusions.Unlock(infusion);
            string? blocked = run.Cleared < unlock ? $"Нужна победа на этаже {unlock}." :
                run.Hero.Infusion == infusion ? "Настой уже выбран." : null;
            return new Choice(node.Name, $"Лечение {run.Hero.HealingWith(infusion)}%. {node.Effect}",
                blocked, new Decision.Infuse(infusion));
        }).ToArray());

    public static Sheet TalentsFor(Character hero)
    {
        var rows = Talents.Branches.SelectMany(branch => branch.Nodes.Select(id =>
        {
            var node = Talents.Describe(id);
            var pair = Talents.Rule(id).Excludes;
            var path = Talents.ShortestPath(id, hero.Learned);
            string? blocked = hero.Has(id) ? "Уже изучено." :
                pair is { } taken && hero.Has(taken) ? $"Уже выбран «{Talents.Describe(taken).Name}»." :
                path.Length > 1 ? $"Стоимость пути в очках — {path.Length}." :
                hero.Points == 0 ? "Нет свободных очков." : null;
            string detail = node.Effect;
            if (pair is { } other)
                detail += $" Выберите этот талант или «{Talents.Describe(other).Name}».";
            if (path.Length > 1)
                detail += " Путь · " + string.Join(" → ", path.Select(t => Talents.Describe(t).Name));
            else if (blocked == null) detail += " Цена · 1 очко.";
            string? warning = pair is { } excluded && blocked == null
                ? $"Изучить «{node.Name}»? В этой ветви станет недоступен талант «{Talents.Describe(excluded).Name}»."
                : null;
            return new Choice(node.Name, detail, blocked, new Decision.Learn(id), Confirmation: warning);
        })).ToArray();
        return new(Screen.Talents, $"Таланты · очков {hero.Points}", rows,
            Math.Max(0, Array.FindIndex(rows, row => row.Blocked == null)));
    }

    public static Sheet Path(Character hero)
    {
        if (hero.Path == Ascendancy.None)
            return new(Screen.Path, "Выбор пути", Talents.Paths(hero.Class).Select(path =>
            {
                var node = Talents.Describe(path);
                var item = Uniques.For(path);
                string sources = string.Join(", ", MonsterLoot.SourcesFor(path).Select(kind => Bestiary.Get(kind).Name));
                return new Choice(node.Name, $"{node.Effect} Добыча · {item.Name}. {item.Effect} Где искать · {sources}.",
                    Order: new Decision.Specialize(path),
                    Confirmation: $"Выбрать путь «{node.Name}»? Сменить его можно только в новом походе.");
            }).ToArray());
        var choices = PathTalents.For(hero.Path).Select(id =>
        {
            var node = PathTalents.Describe(id);
            return new Choice(node.Name, $"Свободных очков {hero.PathPoints}. {node.Effect}",
                PathTalents.Blocked(hero, id), new Decision.Train(id));
        });
        string question = $"Вернуть очки пути за {PathTalents.RefundPrice} золота? Подкласс сохранится.";
        return new(Screen.Path, Talents.Describe(hero.Path).Name, [.. choices,
            new("Сбросить очки", question, hero.Disciplines.Count == 0 ? "Нет вложенных очков." :
                EquipmentMenu.Shortfall(hero.Gold, PathTalents.RefundPrice), new Decision.RefundPath(), Confirmation: question)]);
    }

    public static Choice Switch(Character hero)
    {
        var reserve = hero.ReserveSet;
        string? blocked = hero.CanSwitchSkills ? null : $"Требуется уровень {SkillSet.UnlockLevel}.";
        if (reserve == null)
            return new("Сменить набор", "Первое переключение создаст копию активного набора. Связи, грани и ауры можно настроить отдельно.",
                blocked, new Decision.SwitchSkills());
        return Choice.Cycle(Enumerable.Range(0, hero.SkillSlots).ToArray(), 0, "Сравнить ячейку", slot =>
            new("Сменить набор", $"Ячейка {slot + 1} · Сейчас {Compare(hero.ActiveSet, slot)} Резерв {Compare(reserve, slot)}",
                blocked, new Decision.SwitchSkills()));

        string Compare(SkillSet set, int slot)
        {
            string aura = Auras.Describe(set.Aura).Name;
            if (slot >= set.Skills.Count) return $"· {aura} · свободно.";
            var id = set.Skills[slot];
            var stats = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, set.Aura);
            var links = set.Supports(id);
            var plan = SkillPlan.Preview(hero, stats, id, links, set.FacetOf(id));
            string supports = string.Join(", ", links.Select(s => Skill.Describe(s).Name).DefaultIfEmpty("Без связей"));
            return $"· {aura} · {Skill.Get(id).Name}. {Summary(plan)} {supports}. {Facets.Describe(plan.Facet).Name}.";
        }
    }

    public static Sheet Abilities(Character hero)
    {
        var rows = hero.Skills.Select((id, index) =>
        {
            var plan = SkillPlan.Build(hero, hero.Stats(), id);
            string supports = string.Join(", ", hero.Supports(id).Select(s => Skill.Describe(s).Name).DefaultIfEmpty("Нет связей"));
            return new Choice(Skill.Get(id).Name, $"{Summary(plan)} {supports}. {Facets.Describe(plan.Facet).Name}.",
                Open: () => Modify(hero, index, id))
            { PageSkill = id };
        }).ToList();
        if (hero.Skills.Count < hero.SkillSlots)
            rows.Add(new("Добавить умение", "Заполнить свободную ячейку.", Open: () => Replace(hero, hero.Skills.Count)));
        rows.Add(new("Аура", Auras.Describe(hero.ActiveSet.Aura).Effect,
            hero.Level < Auras.UnlockLevel ? $"Требуется уровень {Auras.UnlockLevel}." : null, Open: () => AurasFor(hero)));
        rows.Add(Switch(hero));
        return new(Screen.Skills, $"Набор {hero.ActiveSet.Number}", rows);
    }

    private static string SkillCost(SkillPlan plan) => plan.LifeCost > 0 ? $"{plan.LifeCost} здоровья" : $"{plan.Cost} маны";

    internal static string Summary(SkillPlan plan) =>
        $"{SkillCost(plan)} · Удар {plan.Hit} × {plan.Hits} · {(plan.Area ? "Все враги" : "Одна цель")}.";

    private static Sheet Modify(Character hero, int index, SkillId id)
    {
        var name = Skill.Get(id).Name;
        return new(Screen.Skills, name, [
            new("Связи", "Поддержки меняют действие и цену приёма. Чтобы снять поддержку, выберите её ещё раз.",
                Open: () => Links(hero, id)),
            new("Грани", Facets.Describe(hero.ActiveSet.FacetOf(id)).Effect,
                hero.Level < Facets.UnlockLevel ? $"Требуется уровень {Facets.UnlockLevel}." : null,
                Open: () => Shapes(hero, id)),
            new("Заменить умение", $"«{name}» останется в книге, но потеряет связи и грань в этом наборе.",
                Open: () => Replace(hero, index))
        ]);
    }

    private static Sheet Replace(Character hero, int index)
    {
        var stats = hero.Stats();
        var choices = Skill.OrdinaryFor(hero).Concat(Grimoire.All)
            .OrderByDescending(id => hero.Knows(id) && !hero.Skills.Contains(id))
            .ThenByDescending(hero.Knows).Select(id =>
            {
                var skill = Skill.Get(id);
                bool trophy = skill.Source != null;
                string source = trophy
                    ? "Трофей · " + string.Join(", ", Grimoire.Sources(id).Select(kind => Bestiary.Get(kind).Name))
                    : hero.Profile.StartsWith(id) ? "Начальное умение." : $"Лавка · {Shop.SkillPrice} золота.";
                string? blocked = hero.Skills.Contains(id) ? "Уже в активном наборе." :
                    hero.Knows(id) ? null : trophy ? "Сначала добудьте страницу." : "Сначала купите книгу в лавке.";
                var plan = SkillPlan.Preview(hero, stats, id, [], Facet.None);
                return new Choice(skill.Name, $"{skill.Description} {Summary(plan)} {source}", blocked,
                    new Decision.SetSkill(index, id))
                { PageSkill = id };
            }).ToArray();
        return new(Screen.Skills, "Книга умений", choices);
    }

    private static Sheet AurasFor(Character hero) => new(Screen.Skills, "Аура", Auras.For(hero.InParty).Select(aura =>
    {
        var entry = Auras.Describe(aura);
        var stats = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, aura);
        return new Choice(entry.Name, $"Мана {hero.Stats().Mana} → {stats.Mana} · Резерв {stats.ReservedMana}. {entry.Effect}",
            hero.ActiveSet.Aura == aura ? "Эта аура уже выбрана." : null, new Decision.Attune(aura));
    }).ToArray());

    private static Sheet Shapes(Character hero, SkillId id)
    {
        var (a, b) = Facets.For(id);
        Facet[] options = [a, b, Facet.None];
        return new(Screen.Skills, "Грани", options.Distinct().Select(facet =>
        {
            var node = Facets.Describe(facet);
            var plan = SkillPlan.Preview(hero, hero.Stats(), id, hero.Supports(id), facet);
            return new Choice(node.Name, $"{Summary(plan)} {node.Effect}",
                hero.ActiveSet.FacetOf(id) == facet ? "Грань уже выбрана." : null, new Decision.Shape(id, facet));
        }).ToArray());
    }

    private static Sheet Links(Character hero, SkillId id)
    {
        var current = hero.Supports(id);
        var stats = hero.Stats();
        var links = Enum.GetValues<Support>().OrderByDescending(current.Contains).Select(s =>
        {
            var node = Skill.Describe(s);
            if (current.Contains(s))
            {
                string also = s == Support.Kindling && current.Contains(Support.Rot) && !Skill.Compatible(Support.Rot, id, [], hero.Level)
                    ? " Снимется и «Гниение»." : "";
                return new Choice($"Снять · {node.Name}", $"Снять поддержку.{also} {node.Effect}", Order: new Decision.Unlink(s));
            }
            string? block = Skill.LinkBlock(s, id, current, hero);
            if (current.Length >= hero.LinkSlots) block ??= "Свободных связей нет.";
            string note = hero.Links.TryGetValue(s, out var from) ? $"Снимется с «{Skill.Get(from).Name}». " : "";
            string preview = block == null ? Summary(SkillPlan.Preview(hero, stats, id, [.. current, s])) : "";
            return new Choice(node.Name, $"{note}{node.Effect} {preview}", block, new Decision.Link(s, id));
        });
        return new(Screen.Skills, "Связи", links.ToArray());
    }
}

namespace BossOfTheDungeons.Presentation.Heroes;

internal sealed class SkillScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;

    public void Open()
    {
        int selected = 0;
        while (!Menu.Exiting)
        {
            var options = Hero.Skills.Select(id =>
                new Option(Skill.Get(id).Name, Skill.IsPartyOnly(id) ? "вручную"
                    : $"{Hero.Supports(id).Length}/{Hero.LinkSlots}")).ToList();
            if (options.Count < Hero.SkillSlots) options.Add(new("Свободное место", "+", Tone.Teal));
            Panel Info(int i)
            {
                var panel = new Panel();
                if (i < Hero.Skills.Count)
                {
                    var id = Hero.Skills[i];
                    SkillInfo.Append(panel, Hero, SkillPlan.Build(Hero, Hero.Stats(), id));
                    foreach (var link in Hero.Supports(id))
                    {
                        var node = Skill.Describe(link);
                        panel.Space();
                        panel.Add(node.Name, Tone.Teal);
                        panel.Add(node.Effect);
                    }
                }
                panel.Space();
                if (i == Hero.Skills.Count) panel.Hint("Enter — выбрать новое умение.");
                if (Hero.Level < Facets.UnlockLevel) panel.Hint($"Грани и ауры откроются на уровне {Facets.UnlockLevel}.");
                else panel.Add($"C · {Auras.Describe(Hero.ActiveSet.Aura).Name} · Мана {Hero.Stats().Mana}", Tone.Blue);
                if (!Hero.CanSwitchSkills) panel.Hint($"На уровне {SkillSet.UnlockLevel} откроются второй набор и вторая поддержка.");
                if (Hero.SkillSlots < 3) panel.Hint("Третье место откроется на уровне 5.");
                if (Hero.SkillSlots < 4) panel.Hint("Четвёртое место откроется после этажа 8.");
                return panel;
            }
            var title = Hero.CanSwitchSkills ? $"Умения и связи · {SkillSets.Name(Hero.ActiveSet)}" : "Умения и связи";
            var shortcuts = new List<Key> { Key.R };
            if (Hero.Level >= Facets.UnlockLevel) shortcuts.Add(Key.E);
            if (Hero.Level >= Auras.UnlockLevel) shortcuts.Add(Key.C);
            if (Hero.CanSwitchSkills) shortcuts.Add(Key.F);
            var page = new Page(title, options, Info)
            {
                Shortcuts = shortcuts,
                Draw = view => SkillScene.Loadout(view, Hero),
                Horizontal = true,
                Tag = $"МАНА {Hero.Stats().Mana}  ·  +{Hero.ManaGain}  ·  {Auras.Describe(Hero.ActiveSet.Aura).Name}"
            };
            var (index, key) = Menu.Select(() => page, selected);
            selected = index;
            if (selected < 0) return;
            if (key == Key.F) SkillSets.Open(session);
            else if (key == Key.C) Attune();
            else if (key == Key.E)
            {
                if (selected < Hero.Skills.Count && !Skill.IsPartyOnly(Hero.Skills[selected])) Shape(Hero.Skills[selected]);
            }
            else if (key == Key.R || selected == Hero.Skills.Count) Replace(selected);
            else selected = Edit(selected);
        }
    }

    private void Attune()
    {
        var choices = Auras.For(Hero.InParty);
        var active = Hero.ActiveSet.Aura;
        var before = Hero.Stats();
        var options = choices.Select(a =>
        {
            var rule = Auras.Describe(a);
            return new Option(rule.Name, a == active ? "сейчас" : a == Aura.None ? "" : $"−{rule.Reserve} м.",
                a == active ? Tone.Teal : Tone.Paper);
        }).ToArray();
        var page = new Page($"Ауры · {SkillSets.Name(Hero.ActiveSet)}", options, i =>
        {
            var aura = choices[i];
            var stats = HeroStats.Calculate(Hero, Hero.Inventory.Equipped.Values, aura);
            var panel = new Panel();
            panel.Title($"Мана {before.Mana} → {stats.Mana} · Резерв {stats.ReservedMana}");
            GearInfo.RuneChanges(panel, before, stats);
            foreach (var id in Hero.Skills)
            {
                var plan = SkillPlan.Build(Hero, stats, id);
                if (plan.Cost > stats.Mana)
                    panel.Add($"× {Skill.Get(id).Name}: нужно {plan.Cost} м.", Tone.Red);
            }
            panel.Add(Auras.Describe(aura).Effect, Tone.Teal);
            if (aura == Aura.Resonance && !Hero.Links.Keys.Any(Skill.IsReaction))
                panel.Add("В этом наборе нет реакций.", Tone.Red);
            if (aura == Aura.Miasma)
                panel.Add($"Урон состояний: {before.DotBonus:+0;-0;0}% → {stats.DotBonus:+0;-0;0}%", Tone.Violet);
            panel.Space();
            panel.Hint("В каждом наборе своя аура. В лагере её можно сменить бесплатно. Выберите «Без ауры», чтобы освободить ману.");
            return panel;
        })
        { Tag = "ОДНА АУРА НА НАБОР", Footer = "↑↓ аура  Enter выбрать  [ ]  Esc назад" };
        int index = Menu.Choose(page, choices.IndexOf(active));
        if (index >= 0 && choices[index] != active) session.Play(new Decision.Attune(choices[index]));
    }

    private void Shape(SkillId id)
    {
        var (a, b) = Facets.For(id);
        Facet[] choices = [a, b, Facet.None];
        var current = Hero.ActiveSet.FacetOf(id);
        var stats = Hero.Stats();
        var before = SkillPlan.Build(Hero, stats, id);
        var options = choices.Select(f => new Option(Facets.Describe(f).Name, f == current ? "сейчас" : "",
            f == current ? Tone.Teal : Tone.Paper)).ToArray();
        var page = new Page($"Грань · {Skill.Get(id).Name}", options, i =>
        {
            var after = SkillPlan.Preview(Hero, stats, id, Hero.Supports(id), choices[i]);
            var panel = new Panel
            {
                { Facets.Describe(choices[i]).Effect, Tone.Teal },
                $"Сейчас: {SkillScene.Summary(before)}",
                $"Выбор:  {SkillScene.Summary(after)}"
            };
            panel.Space();
            SkillInfo.Append(panel, Hero, after);
            return panel;
        })
        {
            Header = new Panel { { "Одна грань на приём · бесплатно", Tone.Copper } },
            Aside = _ => SkillScene.Portrait(id)
        };
        int index = Menu.Choose(page);
        if (index >= 0 && choices[index] != current) session.Play(new Decision.Shape(id, choices[index]));
    }

    private int Edit(int slot)
    {
        var supports = Enum.GetValues<Support>();
        int start = Array.FindIndex(supports, s => Hero.Links.GetValueOrDefault(s) == Hero.Skills[slot]);
        while (!Menu.Exiting)
        {
            var (index, key) = Menu.Select(Supports, start,
                (_, delta) => slot = (slot + delta + Hero.Skills.Count) % Hero.Skills.Count);
            if (index < 0) return slot;
            if (key == Key.R)
            {
                Replace(slot);
                return slot;
            }
            start = index;
            var support = supports[index];
            var skill = Hero.Skills[slot];
            session.Play(Hero.Links.GetValueOrDefault(support) == skill
                ? new Decision.Unlink(support) : new Decision.Link(support, skill));
        }
        return slot;

        Page Supports()
        {
            var skill = Hero.Skills[slot];
            var links = Hero.Supports(skill);
            var choices = supports.Select(s =>
            {
                var node = Skill.Describe(s);
                if (links.Contains(s)) return new Option(node.Name, "снять", Tone.Teal, Marker: "◆");
                int level = Skill.Unlock(s);
                string value = Hero.Rules.SelfReliant && Skill.IsReaction(s) ? "запрет"
                    : level > Hero.Level ? $"ур. {level}" : Hero.Links.ContainsKey(s) ? "перенос" : "";
                string? blocked = Skill.LinkBlock(s, skill, links, Hero);
                if (links.Length >= Hero.LinkSlots) blocked ??= "Сначала снимите поддержку со знаком ◆.";
                return new Option(node.Name, value, Skill.IsReaction(s) ? Tone.Violet : Tone.Paper, blocked);
            }).ToArray();
            return new Page($"Поддержки  ·  {Skill.Get(skill).Name}", choices,
                i => Preview(skill, supports[i], links, choices[i].Blocked != null))
            {
                Tag = $"ГНЁЗДА  {links.Length}/{Hero.LinkSlots}  ·  МАНА  {Hero.Stats().Mana}",
                Header = new Panel
                {
                    { links.Length == 0 ? "◇  Нет поддержек" : $"◆  {Labels.Links(Hero, skill)}", Tone.Teal },
                    { "Enter связать или снять    R сменить умение", Tone.Copper, "Enter связь / снять  R смена умения" }
                },
                Shortcuts = [Key.R],
                Adjust = "умение",
                Draw = view => SkillScene.Supports(view, Hero, slot)
            };
        }
    }

    private void WarnUnlink(Panel panel, Support support, SkillId source)
    {
        if (support == Support.Kindling && Hero.Supports(source).Contains(Support.Rot) &&
            !Skill.Compatible(Support.Rot, source, [], Hero.Level))
            panel.Add("Без поджога от «Огнива» у этого умения снимется и «Гниение».", Tone.Red);
    }

    private void Replace(int slot)
    {
        var skills = Skill.OrdinaryFor(Hero).Concat(Grimoire.All)
            .OrderByDescending(Hero.Trophies.Contains).ThenByDescending(Hero.Knows)
            .ThenBy(id => Skill.Get(id).Source != null).ToArray();
        var options = skills.Select(id =>
        {
            var skill = Skill.Get(id);
            if (skill.Source is { } source)
            {
                string guardian = Bestiary.Get(source).Name;
                bool known = Hero.Knows(id);
                return new Option(skill.Name, known ? "трофей" : guardian, known ? Tone.Gold : Tone.Dim,
                    !known ? $"Трофей может выпасть после победы. Один из источников — {guardian}." :
                    Hero.Skills.Contains(id) ? "Уже на панели." : null);
            }
            return new Option(skill.Name, Hero.Profile.StartsWith(id) ? "старт" : Hero.Knows(id) ? "изучено" : "лавка", Blocked:
                Hero.Skills.Contains(id) ? "Уже на панели." : !Hero.Knows(id) ? $"В лавке за {Domain.Trading.Shop.SkillPrice} золота." : null);
        }).ToArray();
        int index = Menu.Choose(new Page("Выберите умение", options, i =>
        {
            var panel = new Panel();
            var plan = SkillPlan.Preview(Hero, Hero.Stats(), skills[i], [], Facet.None);
            if (Skill.Get(skills[i]).Source != null)
                panel.Add("Трофей · " + string.Join(", ", Grimoire.Sources(skills[i]).Select(k => Bestiary.Get(k).Name)), Tone.Gold);
            SkillInfo.Append(panel, Hero, plan, []);
            if (slot < Hero.Skills.Count)
            {
                panel.Space();
                panel.Hint($"Заменит «{Skill.Get(Hero.Skills[slot]).Name}». Умение потеряет связи и грань.");
            }
            return panel;
        })
        { Aside = i => SkillScene.Portrait(skills[i]), Tag = $"ТРОФЕИ  {Hero.Trophies.Count}/{Grimoire.All.Length}" });
        if (index >= 0) session.Play(new Decision.SetSkill(slot, skills[index]));
    }

    private Panel Preview(SkillId id, Support support, Support[] current, bool blocked)
    {
        var node = Skill.Describe(support);
        var panel = new Panel { { node.Name, Tone.Teal }, node.Effect };
        if (blocked)
        {
            if (Skill.IsReaction(support) && !Hero.Rules.SelfReliant) panel.Hint(SkillInfo.ReactionPrice);
            return panel;
        }
        Support[] links;
        if (current.Contains(support))
        {
            WarnUnlink(panel, support, id);
            links = current.Where(s => s != support && Skill.Compatible(s, id, [], Hero.Level)).ToArray();
            panel.Title("После снятия");
        }
        else
        {
            if (Hero.Links.TryGetValue(support, out var source))
            {
                panel.Add($"Снимется с умения «{Skill.Get(source).Name}».", Tone.Red);
                WarnUnlink(panel, support, source);
            }
            links = [.. current, support];
            panel.Title("После привязки");
        }
        var stats = Hero.Stats();
        var before = SkillPlan.Build(Hero, stats, id);
        var after = SkillPlan.Preview(Hero, stats, id, links);
        panel.Add($"{SkillScene.Summary(before)}  →  {SkillScene.Summary(after)}", Tone.Teal);
        panel.Space();
        SkillInfo.Append(panel, Hero, after, links);
        return panel;
    }
}

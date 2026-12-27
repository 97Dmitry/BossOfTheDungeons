namespace BossOfTheDungeons.GUI;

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
                new Option(Skill.Get(id).Name, $"{Hero.Supports(id).Length}/{Hero.LinkSlots}")).ToList();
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
                if (!Hero.CanSwitchSkills) panel.Hint($"Второй набор и вторая поддержка с уровня {SkillSet.UnlockLevel}.");
                if (Hero.SkillSlots < 3) panel.Hint("Третье умение с уровня 5.");
                return panel;
            }
            var title = Hero.CanSwitchSkills ? $"Умения и связи · {SkillSets.Name(Hero.ActiveSet)}" : "Умения и связи";
            var page = new Page(title, options, Info)
            {
                Shortcuts = Hero.CanSwitchSkills ? [Key.R, Key.F] : [Key.R],
                Draw = view => SkillScene.Loadout(view, Hero),
                Horizontal = true,
                Tag = $"ФОКУС  {Hero.Stats().Focus}  ·  ВОССТ. +{Hero.FocusGain}"
            };
            var (index, key) = Menu.Select(() => page, selected);
            selected = index;
            if (selected < 0) return;
            if (key == Key.F) SkillSets.Open(session);
            else if (key == Key.R || selected == Hero.Skills.Count) Replace(selected);
            else selected = Edit(selected);
        }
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
                string value = level > Hero.Level ? $"ур. {level}" : Hero.Links.ContainsKey(s) ? "перенос" : "";
                string? blocked = Skill.LinkBlock(s, skill, links, Hero.Level);
                if (links.Length >= Hero.LinkSlots) blocked ??= "Сначала снимите поддержку со знаком ◆.";
                return new Option(node.Name, value, Skill.IsReaction(s) ? Tone.Violet : Tone.Paper, blocked);
            }).ToArray();
            return new Page($"Поддержки  ·  {Skill.Get(skill).Name}", choices,
                i => Preview(skill, supports[i], links, choices[i].Blocked != null))
            {
                Tag = $"ГНЁЗДА  {links.Length}/{Hero.LinkSlots}  ·  ФОКУС  {Hero.Stats().Focus}",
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
            panel.Add("Гниение тоже будет снято: оно требует поджог от Огнива.", Tone.Red);
    }

    private void Replace(int slot)
    {
        var skills = Enum.GetValues<SkillId>().Where(id => id != SkillId.Basic).ToArray();
        var options = skills.Select(id =>
        {
            var skill = Skill.Get(id);
            return new Option(skill.Name, $"ур. {skill.Level}", Blocked:
                Hero.Skills.Contains(id) ? "Уже на панели." : Hero.Level < skill.Level ? $"Требуется уровень {skill.Level}." : null);
        }).ToArray();
        int index = Menu.Choose(new Page("Выберите умение", options, i =>
        {
            var panel = new Panel();
            var plan = SkillPlan.Preview(Hero, Hero.Stats(), skills[i], []);
            SkillInfo.Append(panel, Hero, plan, []);
            if (slot < Hero.Skills.Count)
            {
                panel.Space();
                panel.Hint($"Заменит: {Skill.Get(Hero.Skills[slot]).Name}. Связи будут сняты.");
            }
            return panel;
        }));
        if (index >= 0) session.Play(new Decision.SetSkill(slot, skills[index]));
    }

    private Panel Preview(SkillId id, Support support, Support[] current, bool blocked)
    {
        var node = Skill.Describe(support);
        var panel = new Panel { { node.Name, Tone.Teal }, node.Effect };
        if (blocked)
        {
            if (Skill.IsReaction(support)) panel.Hint(SkillInfo.ReactionPrice);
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

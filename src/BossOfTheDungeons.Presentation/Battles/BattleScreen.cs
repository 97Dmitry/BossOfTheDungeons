namespace BossOfTheDungeons.Presentation.Battles;

internal sealed class BattleScreen(Session session)
{
    private Campaign Run => session.Run;
    private Character Hero => session.Hero;

    public bool Open()
    {
        int selected = 0, target = 0;
        bool fresh = session.TakeOpening();
        while (Run.Battle is { } battle && Run.DecisionsLeft > 0 && !session.Finished && !session.Menu.Exiting)
        {
            var view = new BattleView(Hero, battle, Run.Seed, target, Run.LastAction);
            selected = view.Choose(session.Menu, selected, fresh);
            fresh = false;
            if (selected < 0) return false;
            var commands = view.Commands;
            if (selected >= commands.Length)
            {
                if (selected == commands.Length) view.Inspect(session.Menu);
                else Chronicle.OpenCurrent(Run, session.Menu);
                target = view.Target;
                selected = 0;
                continue;
            }
            target = view.Target;
            var command = commands[selected];
            var next = view.Combat.Preview(command)?.Next;
            if (battle.Contract is { Active: true } contract &&
                next is { Life: > 0, Contract.Broken: true } &&
                !session.Menu.Confirm(ContractScreen.Name(contract.Kind),
                    ContractScreen.Violation(contract.Kind, command, view.Combat.Stats.Life) + " Выполнить действие?",
                    "Сорвать контракт"))
                continue;
            if (next?.Life == 0)
            {
                bool proceed = battle.Prayer == Prayer.Return
                    ? session.Menu.Confirm("Возврат по молитве",
                        "Герой погибнет. Молитва вернёт вас к выбору боя. Продолжить?", "Принять возврат")
                    : Run.Atlas is { } trip && !Run.Rules.OneLife
                    ? session.Menu.Confirm("Поражение в Изнанке", new Panel
                    {
                        { AtlasScreen.AtRisk(trip), Tone.Gold },
                        "Вы потеряете добычу вылазки и вернётесь в убежище. Печати останутся. Продолжить?"
                    }, "Принять поражение")
                    : session.Menu.Confirm("Последний ход",
                        "По прогнозу герой погибнет, и поход завершится. Выполнить действие?", "Принять гибель");
                if (!proceed) continue;
            }
            int level = Hero.Level;
            if (!session.Play(new Decision.Act(command))) continue;
            if (Run.Battle == null && Run.LastAction is { } ending)
                session.Menu.Ending = BattleReel.Solo(Hero.Class, ending.Result.Next, ending);
            if (session.Finished) return true;
            fresh = true;
            if (Run.LastReturned) PrayerScreen.Returned(session);
            else if (Run.Atlas?.LastReturn is { } tripResult) new AtlasScreen(session).Returned(tripResult);
            else if (Run.Atlas == null && Run.LastRewards is { } rewards) Victory(rewards, level);
            if (!command.TargetsEnemy()) selected = 0;
        }
        return true;
    }

    private void Victory(Rewards reward, int previousLevel)
    {
        string progress = Run.State switch
        {
            CampaignState.Victory => $"Цель достигнута · {Run.Rules.Name}",
            CampaignState.Crowned when Run.Rules.HasGoal => $"Дальше — Эхо. Цель · {Run.Rules.Goal}",
            CampaignState.Crowned => "Кампания пройдена. Эхо — по желанию.",
            CampaignState.Completed => "Эхо пройдено. Все этажи позади.",
            _ when Run.Depth % Dungeon.BossInterval == 0 =>
                $"Открыт этаж {Run.Depth} · {(Run.EnteredEcho ? "Два хранителя" : "Хранитель")}",
            _ => $"Открыт этаж {Run.Depth}."
        };
        var summary = new Panel
        {
            { progress, Tone.Teal },
            { $"+{reward.Experience} опыта   +{reward.Gold} золота   +{reward.Shards} оск.", Tone.Gold },
            { $"Лечение {reward.HealPercent}% · Жизнь {Hero.Health}/{Hero.Stats().Life}", Tone.Green }
        };
        var last = Run.LastTurn!.Next;
        PrayerScreen.Status(summary, last.Prayer, last.PrayerTriggered, last.Over);
        if (Run.Depth == Prayers.UnlockDepth && PrayerScreen.Unlocked(Run))
            summary.Add("В лавке [6] теперь продают молитвы. Перед боем можно выбрать одну из запаса.", Tone.Violet);
        foreach (var id in reward.Trophies) summary.Add($"Новый приём: {Skill.Get(id).Name}", Tone.Gold);
        EssenceScreen.Drops(summary, reward);
        if (Run.Cleared == 8)
            summary.Add("Открыта четвёртая ячейка умений.", Tone.Teal);
        if (previousLevel < Facets.UnlockLevel && Hero.Level >= Facets.UnlockLevel)
            summary.Add("Открыты грани: E в меню умений.", Tone.Violet);
        if (Run.LastTurn!.Next.Contract is { } contract)
        {
            string result = ContractScreen.Status(contract);
            if (contract.Fulfilled) result += $" · {contract.Reward.Name}";
            summary.Add(result, contract.Broken ? Tone.Red : Tone.Gold);
        }
        if (Hero.Level > previousLevel) summary.Add($"Уровень {Hero.Level}! Очков талантов: {Hero.Points}.", Tone.Teal);
        if (previousLevel < 4 && Hero.Level >= 4) summary.Add("Открыто второе гнездо поддержки.", Tone.Violet);
        if (previousLevel < SkillSet.UnlockLevel && Hero.CanSwitchSkills)
            summary.Add("Второй набор умений: F в лагере.", Tone.Violet);
        if (previousLevel < 5 && Hero.Level >= 5) summary.Add("Открыта третья ячейка умений.", Tone.Violet);
        foreach (var support in Enum.GetValues<Support>().Where(Skill.IsReaction))
            if (!Run.Rules.SelfReliant && previousLevel < Skill.Unlock(support) && Hero.Level >= Skill.Unlock(support))
                summary.Add($"Доступна реакция «{Skill.Describe(support).Name}» в меню связей.", Tone.Violet);
        if (Run.LastTurn.Next.Room.Route == Route.Boss && !Run.EnteredEcho)
            summary.Add(Run.Cleared == Dungeon.BossInterval
                ? "Дары [9]: выберите подкласс и первый талант."
                : $"Дары [9]: +1 очко подкласса. Свободно: {Hero.PathPoints}.", Tone.Violet);
        if (Run.Cleared == Sigils.UnlockFloor) summary.Add("Кузня: открыты руны.", Tone.Violet);
        if (Run.Depth == Essence.FirstFloor) summary.Add("В разведке теперь видны источники эссенций.", Tone.Copper);
        foreach (var infusion in Enum.GetValues<Infusion>())
            if (!Run.Rules.NoFlask && Infusions.Unlock(infusion) == Run.Cleared)
                summary.Add($"Открыт настой «{Infusions.Describe(infusion).Name}» · Дары хранителей [9].", Tone.Teal);
        if (Run.LastTurn!.Next.Room.LeavesSeal)
            summary.Add($"Печать хранителя: сопротивления −{Dungeon.SealPenalty} п. п. (всего −{Hero.ResistancePenalty}).", Tone.Red);
        summary.Space();
        summary.Title("В сумке");
        foreach (var drop in reward.Drops) summary.Add(drop.Name, GearInfo.Color(drop));
        summary.Space();
        summary.Title("Последний ход");
        BattleLog.Append(summary, Run.LastTurn!);
        string next = Run.State == CampaignState.Camp ? "В лагерь" : "Итоги похода";
        var options = new List<Option> { new(next, Color: Tone.Teal) };
        options.AddRange(reward.Drops.Select(item => new Option(item.Name, Color: GearInfo.Color(item))));
        int firstTrophy = options.Count;
        options.AddRange(reward.Trophies.Select(id => new Option(Skill.Get(id).Name, "приём", Tone.Gold)));
        Panel Details(int i)
        {
            if (i == 0) return summary;
            if (i >= firstTrophy)
            {
                var id = reward.Trophies[i - firstTrophy];
                var learned = new Panel { { "Записано в книгу приёмов", Tone.Gold } };
                SkillInfo.Append(learned, Hero, SkillPlan.Build(Hero, Hero.Stats(), id));
                learned.Hint("В лагере откройте «Умения и связи». Нажмите R или выберите свободную ячейку.");
                return learned;
            }
            var drop = reward.Drops[i - 1];
            if (Run.State != CampaignState.Camp) return GearInfo.Describe(drop);
            var panel = GearInfo.Compare(Hero, drop, Hero.Inventory.PreferredSlot(drop));
            panel.Space();
            panel.Hint("Enter — открыть находку в сумке.");
            return panel;
        }
        int pick = session.Menu.Choose(new Page($"Победа · Этаж {Run.Cleared} пройден", options, Details)
        {
            Header = BattleNotes.Solo(last, Run.LastAction) is { } note ? [note] : [],
            Tag = Labels.Progress(Run),
            Aside = i => i == 0 ? Illustrations.Camp(Hero) :
                i >= firstTrophy ? SkillScene.Portrait(reward.Trophies[i - firstTrophy]) : Illustrations.Gear(reward.Drops[i - 1])
        });
        if (pick >= firstTrophy && Run.State == CampaignState.Camp)
            new SkillScreen(session).Open();
        else if (pick > 0 && Run.State == CampaignState.Camp)
        {
            int firstDrop = Hero.Inventory.Bag.Count - reward.Drops.Length;
            new GearScreen(session).Inspect(firstDrop + pick - 1);
        }
    }
}

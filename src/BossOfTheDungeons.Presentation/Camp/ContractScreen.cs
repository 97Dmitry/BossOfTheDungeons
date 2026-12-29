namespace BossOfTheDungeons.Presentation.Camp;

internal static class ContractScreen
{
    public static string Name(ContractKind kind) => kind switch
    {
        ContractKind.Pilgrimage => "Три тропы",
        ContractKind.Abstinence => "Сухая чаша",
        ContractKind.Haste => "До звона",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static string Rule(ContractKind kind) => kind switch
    {
        ContractKind.Pilgrimage => "За три этажа победите в каждом из трёх залов по разу. Порядок любой.",
        ContractKind.Abstinence => $"Без фляги. После каждого действия и урона состояний — минимум {EchoContract.LifePercent}% жизни до лечения за победу.",
        ContractKind.Haste => $"Выиграйте три боя за {EchoContract.TurnLimit} тактов суммарно.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string Violation(ContractKind kind, Command command, int maximumLife) => kind switch
    {
        ContractKind.Abstinence when command.Kind == ActionKind.Flask => "Фляга сорвёт контракт.",
        ContractKind.Abstinence => $"Жизнь ниже порога ({EchoContract.MinimumLife(maximumLife)}). Контракт будет сорван.",
        ContractKind.Haste => $"Лимит в {EchoContract.TurnLimit} тактов исчерпан. Контракт будет сорван.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string Status(EchoContract contract)
    {
        if (contract.Broken) return "Контракт сорван";
        if (contract.Fulfilled) return "Контракт выполнен";
        string progress = contract.Kind switch
        {
            ContractKind.Haste => $"{TacticalInfo.Time(contract.Time)}/{EchoContract.TurnLimit} т.",
            _ => $"{contract.Wins}/{EchoContract.Rooms}"
        };
        return $"{Name(contract.Kind)} {progress}";
    }

    public static void AppendStatus(Panel panel, Battle battle)
    {
        if (battle.Contract is { } contract)
            panel.Add(Status(contract), contract.Broken ? Tone.Red : contract.Fulfilled ? Tone.Gold : Tone.Violet);
    }

    public static void RouteHint(Panel panel, Campaign run, Route route)
    {
        if (run.OffersContracts)
            panel.Add($"[C] Контракт на 3 боя · {EchoContract.Price} оск.", Tone.Violet);
        else if (run.Contract is { } active)
        {
            if (active.BreaksOn(route))
                panel.Add("[C] Повтор зала сорвёт контракт!", Tone.Red);
            else panel.Add($"[C] {Status(active)} · {active.Reward.BaseName}", Tone.Violet);
        }
    }

    public static void Open(Session session)
    {
        var run = session.Run;
        if (run.Contract is { } active)
        {
            var panel = new Panel { { Status(active), Tone.Teal }, Rule(active.Kind) };
            if (active.Kind == ContractKind.Pilgrimage)
            {
                var left = Dungeon.Routes(run.Depth).Except(active.Visited);
                panel.Add("Остались: " + string.Join(", ", left.Select(r => Dungeon.Describe(r, run.Depth).Name)));
            }
            panel.Space();
            panel.Title($"Награда после этажа {active.Reward.Level - 1}");
            panel.AddRange(GearInfo.Compare(run.Hero, active.Reward, active.Order.Slot));
            session.Menu.Show("Ваш контракт", panel);
            return;
        }
        if (!run.OffersContracts) return;

        var orders = Enum.GetValues<ContractKind>().Select(k => EchoContract.Options(k).ToArray()).ToArray();
        int target = 0, count = orders[0].Length, selected = 0;
        int lastDepth = run.Depth + EchoContract.Rooms - 1;
        Page Build()
        {
            var offers = orders.Select(row => run.Offer(row[target])!).ToArray();
            string? blocked = run.Hero.Shards < EchoContract.Price ? "Не хватает осколков. Разберите вещи в сумке." : null;
            var choices = offers.Select(o => new Option(Name(o.Kind), o.Kind switch
            {
                ContractKind.Pilgrimage => "разные залы",
                ContractKind.Abstinence => $"≥{EchoContract.LifePercent}% жизни",
                _ => $"≤{EchoContract.TurnLimit} тактов"
            }, Tone.Gold, blocked)).ToArray();
            var item = offers[0].Reward;
            string slot = Labels.SlotName(offers[0].Order.Slot);
            string basis = item.Type == ItemTypeEnum.Weapon ? $"{slot} · {item.BaseName}" : slot;
            Panel Details(int i)
            {
                var offer = offers[i];
                var panel = new Panel { { Rule(offer.Kind), Tone.Teal } };
                panel.AddRange(GearInfo.Compare(run.Hero, offer.Reward, offer.Order.Slot));
                panel.Space();
                panel.Hint("Вручат после третьей победы. Одно место для ковки свободно.");
                panel.Hint("При нарушении условия вы сохраните обычную добычу. Взнос не возвращается.");
                return panel;
            }
            return new Page($"Контракты Эха · Этажи {run.Depth}–{lastDepth}", choices, Details)
            {
                Header = new Panel
                {
                    { $"← {basis} →   {target + 1}/{count}", Tone.Gold },
                    { $"Взнос {EchoContract.Price} оск.  ·  У вас {run.Hero.Shards}", Tone.Violet }
                },
                Aside = i => Illustrations.Gear(offers[i].Reward),
                Adjust = "награда",
                Tag = "ОДИН НА ВЫБОР",
                Footer = "↑↓ условие  ←→ награда  Enter выбрать  [ ] текст  Esc назад"
            };
        }
        while (!session.Menu.Exiting)
        {
            selected = session.Menu.Choose(Build, selected, (_, step) => target = (target + step + count) % count);
            if (selected < 0) return;
            var order = orders[selected][target];
            var reward = run.Offer(order)!.Reward;
            var question = new Panel
            {
                Rule(order.Kind),
                { $"Награда: {reward.Name}", Tone.Gold },
                { $"Взнос {EchoContract.Price} оск. не возвращается.", Tone.Red }
            };
            if (!session.Menu.Confirm(Name(order.Kind), question, "Подписать")) continue;
            session.Play(order);
            return;
        }
    }
}

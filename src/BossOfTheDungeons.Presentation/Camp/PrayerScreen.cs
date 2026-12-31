namespace BossOfTheDungeons.Presentation.Camp;

// A purchase puts one copy in the buyer's stock. Only an accepted encounter
// consumes it. Leaving the picker never records a separate "armed" state.
internal static class PrayerScreen
{
    internal static bool Unlocked(Campaign run) =>
        !run.Rules.HasGoal && run.Depth >= Prayers.UnlockDepth;

    internal static void Stock(Panel panel, Character hero)
    {
        var owned = Prayers.All.Where(p => hero.Count(p) > 0)
            .Select(p => $"{Prayers.Name(p)} ×{hero.Count(p)}").ToArray();
        if (owned.Length > 0) panel.Add("Молитвы · " + string.Join(" · ", owned), Tone.Violet);
        else panel.Hint("Запас пуст. Купите молитву в лавке.");
    }

    internal sealed record Offer(Option Row, Panel Details, Decision Purchase);

    internal static IEnumerable<Offer> Offers(Character hero, Shop shop)
    {
        Offer Make(string name, int price, bool available, int stock, Decision purchase, string rule)
        {
            string? blocked = !available ? "Уже куплено. Дождитесь обновления лавки."
                : hero.Gold < price ? "Не хватает золота." : null;
            var row = new Option(name, available ? $"{price} з." : "куплено", Tone.Violet, blocked);
            var panel = new Panel
            {
                { $"{name} · запас {stock}", Tone.Gold },
                { $"Цена {price} золота · у вас {hero.Gold}", Tone.Copper },
                rule
            };
            if (purchase is Decision.BuyPrayer)
                panel.Hint("Перед боем вы сможете выбрать одну молитву из запаса.");
            return new Offer(row, panel, purchase);
        }
        foreach (var prayer in Prayers.All)
            yield return Make(Prayers.Name(prayer), Prayers.Price(prayer), shop.Available(prayer),
                hero.Count(prayer), new Decision.BuyPrayer(prayer), Prayers.Description(prayer));
        if (hero.InParty && shop.RescueOffer is { } item)
            yield return Make(Rescues.Name(item), Rescues.Price(item), true, hero.Count(item),
                new Decision.BuyRescue(item), item == Rescue.Spark
                    ? "В свой ход воскресите союзника с 25% жизни. Нужно согласие обоих. Каждого можно воскресить так лишь раз за бой."
                    : "Между боями воскресите союзника с 50% нового запаса жизни. Его характеристики снизятся до конца похода. Нужно согласие обоих.");
    }

    internal static void Shop(Session session)
    {
        int selected = 0;
        while (!session.Menu.Exiting)
        {
            var offers = Offers(session.Hero, session.Run.Shop).ToArray();
            selected = session.Menu.Choose(new Page("Молитвы", offers.Select(o => o.Row).ToArray(), i => offers[i].Details)
            {
                Header = new Panel { { $"Золото {session.Hero.Gold} · по одной каждого вида", Tone.Copper } },
                Tag = session.Hero.Name
            }, selected);
            if (selected < 0) return;
            var offer = offers[selected];
            if (session.Menu.Confirm("Купить молитву", offer.Details, "Купить в запас"))
                session.Play(offer.Purchase);
        }
    }

    private static string Destination(Atlas? city) => city switch
    {
        null => "к выбору зала",
        { InTrial: true } => "к выбору следующего правителя",
        { Active: not null } => "на развилку с прежней добычей",
        _ => "к выбору карты в убежище"
    };

    private static Panel Cost(Prayer prayer, Character owner, int? seat, Atlas? city)
    {
        int count = owner.Count(prayer);
        string payer = seat is int i ? $"Герой {i + 1} {owner.Name}" : owner.Name;
        var panel = new Panel
        {
            { $"Молитва «{Prayers.Name(prayer)}»", Tone.Violet },
            { $"{payer} · запас {count} → {count - 1}", Tone.Gold },
            { "Молитва расходуется при входе в бой, даже если она не сработает.", Tone.Dim },
            Prayers.Description(prayer)
        };
        if (prayer == Prayer.Return)
            panel.Add($"Возврат {Destination(city)}.", Tone.Teal);
        return panel;
    }

    internal static void Proposal(Panel panel, PartyCampaign run, PartyDecision.Propose proposal)
    {
        if (proposal.Payer is int seat && proposal.Action.ChosenPrayer is not Prayer.None)
            panel.AddRange(Cost(proposal.Action.ChosenPrayer, run.Heroes[seat], seat, run.Atlas));
        else panel.Hint("Без молитвы");
    }

    private sealed record Choice(Prayer Prayer, Option Row, Panel Details);

    private static Choice? Choose(Session session)
    {
        var hero = session.Hero;
        var choices = new List<Choice>
        {
            new(Prayer.None, new Option("Без молитвы", Color: Tone.Teal),
                new Panel { "Вы сохраните запас. В бою выбрать молитву уже нельзя." })
        };
        if (!hero.Alive) return choices[0];
        foreach (var prayer in Prayers.All)
        {
            int count = hero.Count(prayer);
            if (count == 0) continue;
            choices.Add(new(prayer, new Option(Prayers.Name(prayer), $"×{count}", Tone.Violet),
                Cost(prayer, hero, null, session.Run.Atlas)));
        }
        if (choices.Count == 1) return choices[0];
        var page = new Page("Молитва перед боем", choices.Select(c => c.Row).ToArray(), i => choices[i].Details)
        {
            Header = new Panel { { "Одна молитва на бой", Tone.Copper } },
            Tag = "ВХОД В БОЙ"
        };
        int index = session.Menu.Choose(page);
        if (index < 0) return null;
        var choice = choices[index];
        return choice.Prayer == Prayer.None || session.Menu.Confirm("Войти с молитвой", choice.Details, "Войти в бой")
            ? choice : null;
    }

    internal static bool Enter(Session session, Decision.Encounter entry)
    {
        Decision selection = entry;
        if (Unlocked(session.Run))
        {
            var choice = Choose(session);
            if (choice == null) return false;
            if (session.Run.LastReturned && choice.Prayer == Prayer.None &&
                !session.Menu.Confirm("Войти без молитвы",
                    "Прошлая молитва уже потрачена. Войти в новый бой без неё?", "Войти без молитвы"))
                return false;
            selection = entry.WithPrayer(choice.Prayer);
        }
        if (!session.Play(selection)) return false;
        if (session.Run.LastReturned) Returned(session);
        return true;
    }

    internal static void Returned(Session session)
    {
        var run = session.Run;
        var panel = new Panel
        {
            { "Молитва о возврате сработала.", Tone.Gold },
            $"Вы вернулись {Destination(run.Atlas)}. Снова выберите условия боя.",
            $"Жизнь {run.Hero.Health} · фляга {run.Hero.Flasks}/{Character.MaxFlasks}",
            $"Молитв о возврате в запасе · {run.Hero.Count(Prayer.Return)}"
        };
        if (run.Atlas?.Active != null) panel.Add(AtlasScreen.AtRisk(run.Atlas), Tone.Copper);
        panel.Hint("В разборе у этого боя стоит отметка «Возврат».");
        session.Menu.Show("Возврат", panel, "К выбору");
    }

    internal static void Status(Panel panel, Prayer prayer, bool triggered, bool over, int? payer = null)
    {
        if (prayer == Prayer.None) return;
        string state = triggered ? "сработала" : over ? "не сработала" : "действует";
        panel.Add($"Молитва «{Prayers.Name(prayer)}» · {state}", Tone.Violet);
        if (payer is int seat) panel.Add($"Молитву дал герой {seat + 1}", Tone.Copper);
        if (!over && !triggered) panel.Hint(Prayers.Description(prayer));
    }
}

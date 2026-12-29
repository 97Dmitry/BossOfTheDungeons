using BossOfTheDungeons.Shopping;

namespace BossOfTheDungeons.GUI;

// A purchase puts one copy in the buyer's stock. Only an accepted encounter
// consumes it. Leaving the picker never records a separate "armed" state.
internal static class PrayerScreen
{
    internal static bool Unlocked(Campaign run) =>
        run.Tactical && !run.Rules.HasGoal && run.Depth >= Prayers.UnlockDepth;

    internal static void Stock(Panel panel, Character hero)
    {
        var owned = Prayers.All.Where(p => hero.Count(p) > 0)
            .Select(p => $"{Prayers.Name(p)} ×{hero.Count(p)}").ToArray();
        if (owned.Length > 0) panel.Add("Молитвы · " + string.Join(" · ", owned), Tone.Violet);
        else panel.Hint("Без молитвы · купить можно в лавке.");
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
                panel.Hint("Покупка пополнит запас. Выберите одну молитву перед входом в бой.");
            return new Offer(row, panel, purchase);
        }
        foreach (var prayer in Prayers.All)
            yield return Make(Prayers.Name(prayer), Prayers.Price(prayer), shop.Available(prayer),
                hero.Count(prayer), new Decision.BuyPrayer(prayer), Prayers.Description(prayer));
        if (hero.InParty && shop.RescueOffer is { } item)
            yield return Make(Rescues.Name(item), Rescues.Price(item), true, hero.Count(item),
                new Decision.BuyRescue(item), item == Rescue.Spark
                    ? "В свой ход поднимите союзника с 25% жизни. Нужно согласие обоих. Один раз за бой на каждого павшего."
                    : "Между боями верните союзника с 50% нового максимума жизни. Его характеристики снизятся до конца похода. Нужно согласие обоих.");
    }

    internal static void Shop(Session session)
    {
        int selected = 0;
        while (!session.Menu.Exiting)
        {
            var offers = Offers(session.Hero, session.Run.Shop).ToArray();
            selected = session.Menu.Choose(new Page("Молитвы", offers.Select(o => o.Row).ToArray(), i => offers[i].Details)
            {
                Header = new Panel { { $"Золото {session.Hero.Gold} · по одной за обновление", Tone.Copper } },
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
            Prayers.Description(prayer)
        };
        if (prayer == Prayer.Return)
            panel.Add($"Возврат {Destination(city)}.", Tone.Teal);
        panel.Hint("Спишется при входе. Если условие не наступит, молитва пропадёт.");
        return panel;
    }

    internal static void Proposal(Panel panel, PartyCampaign run, PartyDecision.Propose proposal)
    {
        if (proposal.Payer is int seat && proposal.Action.ChosenPrayer is not Prayer.None)
            panel.AddRange(Cost(proposal.Action.ChosenPrayer, run.Heroes[seat], seat, run.Atlas));
        else panel.Hint("Без молитвы");
    }

    private sealed record Choice(Prayer Prayer, int? Seat, Option Row, Panel Details);

    private static Choice? Choose(Menu menu, Atlas? city, IReadOnlyList<Character> heroes, bool party)
    {
        var choices = new List<Choice>
        {
            new(Prayer.None, null, new Option("Без молитвы", Color: Tone.Teal),
                new Panel { "Запасы останутся у владельцев. После входа добавить молитву нельзя." })
        };
        for (int i = 0; i < heroes.Count; i++)
        {
            var owner = heroes[i];
            if (!owner.Alive) continue;
            foreach (var prayer in Prayers.All)
            {
                int count = owner.Count(prayer);
                if (count == 0) continue;
                int? seat = party ? i : null;
                string stock = party ? $"Герой {i + 1} ×{count}" : $"×{count}";
                choices.Add(new(prayer, seat, new Option(Prayers.Name(prayer), stock, Tone.Violet),
                    Cost(prayer, owner, seat, city)));
            }
        }
        if (choices.Count == 1) return choices[0];
        var page = new Page("Молитва перед боем", choices.Select(c => c.Row).ToArray(), i => choices[i].Details)
        {
            Header = new Panel { { party ? "Одна молитва на весь отряд" : "Одна молитва на бой", Tone.Copper } },
            Tag = party ? "ПРЕДЛОЖЕНИЕ" : "ВХОД В БОЙ"
        };
        int index = menu.Choose(page);
        if (index < 0) return null;
        var choice = choices[index];
        return party || choice.Prayer == Prayer.None || menu.Confirm("Войти с молитвой", choice.Details, "Войти в бой")
            ? choice : null;
    }

    internal static PartyDecision.Propose? Propose(Menu menu, PartyCampaign run, int viewer, Decision.Encounter entry)
    {
        if (viewer != run.Leader ||
            run.State is not (CampaignState.Camp or CampaignState.Crossroads)) return null;
        var choice = Choose(menu, run.Atlas, run.Heroes, party: true);
        return choice == null ? null : new(viewer, entry.WithPrayer(choice.Prayer), choice.Seat);
    }

    internal static bool Enter(Session session, Decision.Encounter entry)
    {
        Decision selection = entry;
        if (Unlocked(session.Run))
        {
            var choice = Choose(session.Menu, session.Run.Atlas, [session.Hero], party: false);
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
            $"Вы вернулись {Destination(run.Atlas)}. Для нового боя выберите условия заново.",
            $"Жизнь {run.Hero.Health} · фляга {run.Hero.Flasks}/{Character.MaxFlasks}",
            $"Потрачена одна молитва. Осталось {run.Hero.Count(Prayer.Return)}."
        };
        if (run.Atlas?.Active != null) panel.Add(AtlasScreen.AtRisk(run.Atlas), Tone.Copper);
        panel.Hint("Бой сохранён в разборе с отметкой «Возврат».");
        session.Menu.Show("Возврат", panel, "К выбору");
    }

    internal static void Status(Panel panel, Prayer prayer, bool triggered, bool over, int? payer = null)
    {
        if (prayer == Prayer.None) return;
        string state = triggered ? "сработала" : over ? "не сработала" : "действует";
        panel.Add($"Молитва «{Prayers.Name(prayer)}» · {state}", Tone.Violet);
        if (payer is int seat) panel.Add($"Заплатил герой {seat + 1}", Tone.Copper);
        if (!over && !triggered) panel.Hint(Prayers.Description(prayer));
    }
}

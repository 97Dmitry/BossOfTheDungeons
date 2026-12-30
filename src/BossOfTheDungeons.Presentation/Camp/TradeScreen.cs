namespace BossOfTheDungeons.Presentation.Camp;

internal static class TradeScreen
{
    internal static string? Status(Campaign run)
    {
        if (run.DisplayDepth != CampTrade.Floor) return null;
        if (run.Trade is { } offer)
            return $"X · {offer.Name} · {offer.Gold:+0;−0} з. {offer.Shards:+0;−0} оск.";
        return run.TradeResult?.Accepted switch
        {
            true => $"Обмен · {run.TradeResult.Terms}",
            false => "Вы отказались от обмена.",
            null => null
        };
    }

    public static void Open(Session session, CampTrade offer)
    {
        var hero = session.Hero;
        int gold = hero.Gold + offer.Gold, shards = hero.Shards + offer.Shards;
        string? blocked = offer.CanAccept(hero) ? null : gold < 0
            ? $"Не хватает золота · {-gold}." : $"Не хватает осколков · {-shards}.";
        string path = session.Run.SecretUnlocked ? $"Путь в склеп уже известен · этаж {Dungeon.SecretDepth}."
            : $"Обмен откроет склеп · этаж {Dungeon.SecretDepth}.";
        string refuse = session.Run.SecretUnlocked ? "Путь в склеп останется открытым."
            : "После отказа склеп останется закрыт.";
        var accept = new Panel
        {
            { blocked == null ? $"Золото {hero.Gold} → {gold}" : $"Золото {hero.Gold}", Tone.Gold },
            { blocked == null ? $"Осколки {hero.Shards} → {shards}" : $"Осколки {hero.Shards}", Tone.Teal },
            { path, Tone.Violet },
            offer.Story
        };
        var decline = new Panel { "Ресурсы не изменятся.", { refuse, Tone.Violet }, "Повторить обмен будет нельзя." };
        Option[] options = [new("Обменять", Color: Tone.Gold, Blocked: blocked), new("Отказаться")];
        var page = new Page($"Обмен · {offer.Name}", options, i => i == 0 ? accept : decline)
        {
            Header = new Panel { { offer.Terms, Tone.Gold }, "При входе в зал предложение пропадёт." },
            Aside = _ => Illustrations.Traveller(offer),
            Footer = "1 обмен  2 отказ  Esc отложить"
        };
        int index = session.Menu.Choose(page);
        if (index < 0) return;
        if (session.Menu.Confirm(offer.Name, index == 0 ? accept : decline, options[index].Label))
            session.Play(new Decision.Bargain(index == 0));
    }
}

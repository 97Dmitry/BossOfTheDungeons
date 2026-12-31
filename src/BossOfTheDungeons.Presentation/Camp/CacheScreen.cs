namespace BossOfTheDungeons.Presentation.Camp;

internal static class CacheScreen
{
    internal static string? Status(Campaign run)
    {
        if (run.DisplayDepth != CampCache.Floor) return null;
        if (run.Cache is { } cache) return $"X · {CampCache.Name} · {cache.Price} з. за {cache.Shards} оск.";
        if (run.CacheResult is not { } result) return null;
        return result.Opened == true
            ? $"Тайник открыт · −{result.Price} з. · +{result.Shards} оск."
            : "Тайник оставлен у колодца.";
    }

    public static void Open(Session session, CampCache cache)
    {
        var hero = session.Hero;
        string? blocked = hero.Gold < cache.Price ? $"Не хватает {cache.Price - hero.Gold} золота." : null;
        string cost = $"Золото {hero.Gold} → {hero.Gold - cache.Price}";
        string reward = $"Осколки {hero.Shards} → {hero.Shards + cache.Shards}";
        Option[] options =
        [
            new("Осмотреть", $"{cache.Price} з.", Tone.Gold, blocked),
            new("Пройти мимо", "бесплатно")
        ];
        var page = new Page(CampCache.Name, options, i => i == 0
            ? new Panel
            {
                "В колодце застрял свёрток с осколками. Смотритель поможет его достать.",
                { blocked == null ? cost : $"У вас {hero.Gold} золота.", Tone.Gold },
                { reward, Tone.Teal },
                "Осмотр не заменит бой за этаж."
            }
            : new Panel
            {
                "Свёрток останется в колодце. Вы сохраните золото.",
                "После отказа или входа в зал вернуться за свёртком нельзя."
            })
        {
            Header = new Panel
            {
                { $"Цена {cache.Price} золота · Награда {cache.Shards} оск.", Tone.Gold },
                { $"В свёртке схема склепа · этаж {Dungeon.SecretDepth}.", Tone.Teal }
            },
            Aside = _ => Illustrations.Well,
            Footer = "1 осмотреть  2 мимо  Esc отложить"
        };
        int choice = session.Menu.Choose(page);
        if (choice < 0) return;
        bool open = choice == 0;
        var question = open
            ? new Panel { $"Заплатить смотрителю {cache.Price} золота?", { cost, Tone.Gold }, { reward, Tone.Teal },
                $"Получите схему склепа · этаж {Dungeon.SecretDepth}." }
            : new Panel { "Оставить тайник навсегда?", "Золото и осколки не изменятся." };
        if (session.Menu.Confirm(CampCache.Name, question, options[choice].Label))
            session.Play(new Decision.Cache(open));
    }
}

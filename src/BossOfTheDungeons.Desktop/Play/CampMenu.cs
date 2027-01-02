using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Crafting;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal static class CampMenu
{
    public static IEnumerable<Choice> Choices(Campaign run, Discoveries? known)
    {
        var hero = run.Hero;
        var life = hero.Stats().Life;
        var stories = run.Story;
        if (run.Atlas == null)
        {
            foreach (var route in run.Routes)
            {
                var room = run.Scout(route);
                var (gold, experience, shards, heal) = Rewards.Guaranteed(room);
                var node = Dungeon.Describe(route, run.DisplayDepth);
                string detail = $"{Scout(room)}. Золото +{gold} · Опыт +{experience} · Лечение {heal}%";
                if (stories.LastOrDefault() is { Options.Length: > 0 } open)
                    detail = $"После входа встреча «{open.Title}» закончится. " + detail;
                if (shards > 0) detail += $" · Осколки +{shards}";
                if (room.Hunt != null) detail += $" · Охота за «{room.Hunt.Prize.Name}»";
                if (room.LeavesSeal) detail += $" · Печать −{Dungeon.SealPenalty} п. п. сопротивлений";
                if (run.Cache != null) detail += ". Вход закроет тайник у колодца.";
                if (run.Trade != null) detail += ". После входа путник уйдёт.";
                if (run.SecretUnlocked && run.DisplayDepth == Dungeon.SecretDepth)
                    detail += route == Route.Secret
                        ? ". Реликвия без печати. Защититесь от «Взыскания» — сохраните ману и наложите шок."
                        : ". Победа закроет тайный проход.";
                bool violation = run.Contract?.BreaksOn(route) == true;
                string? warning = violation ? $"Вход в зал «{node.Name}» сорвёт контракт «Три тропы»." : null;
                if (route == Route.Secret)
                    warning = "Войти в Затопленный склеп? «Взыскание» Сборщика долгов сильнее при кровотечении. За победу — реликвия и проход на седьмой этаж.";
                if (run.Contract != null)
                    detail = violation ? $"Контракт сорвётся! {detail}" : $"{Progress(run.Contract)}. {detail}";
                yield return Encounter(run, node.Name, detail, new Decision.Enter(route), warning, room);
            }
        }
        else
            foreach (var option in AtlasMenu.Refuge(run)) yield return option;

        yield return new("Снаряжение", $"Вещей в сумке {hero.Inventory.Bag.Count}. Примерьте находки перед боем.",
            hero.Inventory.Bag.Count == 0 ? "Сумка пуста." : null, Open: () => EquipmentMenu.Gear(hero));
        yield return new("Таланты", $"Свободных очков {hero.Points}. Выберите талант, чтобы увидеть путь к нему.",
            Open: () => Growth.TalentsFor(hero));
        yield return new("Отдых", $"Восстановить до половины запаса здоровья за {run.RestPrice} золота.",
            hero.LifeAt(life) == life ? "Здоровье уже полное." : hero.Gold < run.RestPrice ? "Недостаточно золота." : null,
            new Decision.Rest())
        { Site = CampSite.Fire };
        yield return new("Герой", $"{run.Rules.Name} · {run.Rules.Goal}. Проверьте характеристики, снимите вещь, смените настой или сбросьте таланты.",
            Open: () => Growth.Hero(run));
        yield return new("Путь героя", hero.Path == Ascendancy.None
            ? "Сравните таланты трёх подклассов. Выбор останется с вами до конца похода."
            : $"{Talents.Describe(hero.Path).Name} · Очки: {hero.PathPoints}. За {PathTalents.RefundPrice} золота можно вернуть все очки подкласса.",
            run.Cleared < Dungeon.BossInterval ? "Победите Ключника." : null, Open: () => Growth.Path(hero));
        yield return new("Умения", $"Набор {hero.ActiveSet.Number} · Связи, грани и ауры. Измените набор перед боем.",
            Open: () => Growth.Abilities(hero));
        yield return new("Лавка", "Купить оружие, доспехи, умения и молитвы. Продать вещи или разобрать на осколки.",
            Open: () => EquipmentMenu.ShopFor(run))
        { Site = CampSite.Market };
        yield return new("Кузня", "Выберите вещь в сумке. Здесь можно изменить или перенести свойство, нанести руну и закалить вещь.",
            hero.Inventory.Bag.Count == 0 ? "Сначала снимите вещь в разделе «Герой»." : null,
            Open: () => EquipmentMenu.Forge(run))
        { Site = CampSite.Forge };
        if (run.Cache is { } cache)
            yield return new(CampCache.Name, $"Осмотр стоит {cache.Price} золота. Внутри схема прохода на шестом этаже и осколки для кузни (×{cache.Shards}). " +
                "Когда войдёте в следующий зал, тайник закроется.", Open: () => Well(hero, cache))
            { Site = CampSite.Well };
        if (run.Trade is { } offer)
            yield return new(offer.Name, $"{offer.Story} {offer.Terms}. {Clue(run)}",
                Open: () => Bargain(run, offer))
            { Site = CampSite.Well };
        if (run.OffersContracts)
            yield return new("Контракты", $"До следующих врат. Примерьте награду до подписания. Взнос — {EchoContract.Price} осколка.",
                Open: () => Contracts(run));
        if (run.Contract is { } contract)
            yield return new("Контракт", Progress(contract), Open: () => new(Screen.Contracts, "Контракт", [
                new(contract.Reward.Name, $"{Rule(contract.Kind).Effect} {EquipmentMenu.ItemInfo(contract.Reward)}")]));
        if (stories.Length > 0) yield return StoryBook.Link(stories);
        yield return FieldGuide.Link(() => (known ?? Discoveries.Empty).Include(run));
    }

    private static Sheet Well(Character hero, CampCache cache)
    {
        string cost = $"Золото {hero.Gold} → {hero.Gold - cache.Price}. Осколки {hero.Shards} → {hero.Shards + cache.Shards}.";
        string? blocked = EquipmentMenu.Shortfall(hero.Gold, cache.Price);
        string detail = blocked == null ? cost : $"Цена {cache.Price} золота. Осколков в тайнике — {cache.Shards}.";
        return new(Screen.Cache, CampCache.Name, [
            new("Осмотреть", $"Смотритель достанет свёрток со схемой прохода в Затопленный склеп на шестом этаже. {detail}",
                blocked, new Decision.Cache(true), Confirmation: $"Заплатить смотрителю {cache.Price} золота? {cost}"),
            new("Пройти мимо", "Золото останется у вас. Тайник больше не открыть.",
                Order: new Decision.Cache(false), Confirmation: "Оставить тайник навсегда? Золото и осколки не изменятся.")
        ]);
    }

    private static string Clue(Campaign run) => run.SecretUnlocked
        ? "Схема склепа уже у вас. Путь останется открытым."
        : "За сделку путник покажет проход в Затопленный склеп на шестом этаже.";

    private static Sheet Bargain(Campaign run, CampTrade offer)
    {
        var hero = run.Hero;
        string? blocked = offer.CanAccept(hero) ? null :
            offer.Gold < 0 ? "Не хватает золота." : "Не хватает осколков.";
        string terms = blocked == null
            ? $"Золото {hero.Gold} → {hero.Gold + offer.Gold}. Осколки {hero.Shards} → {hero.Shards + offer.Shards}."
            : offer.Terms;
        string pass = run.SecretUnlocked ? "Схема склепа останется у вас." : "Тайный проход в склеп останется закрытым.";
        return new(Screen.Bargain, offer.Name, [
            new("Обменять", $"{offer.Story} {terms} {Clue(run)}", blocked,
                new Decision.Bargain(true), Confirmation: $"Заключить сделку? {terms} {Clue(run)}"),
            new("Отказаться", $"Путник уйдёт. {pass}", Order: new Decision.Bargain(false),
                Confirmation: $"Отказаться от обмена до конца похода? {pass}")
        ]);
    }

    public static string Scout(Dungeon room)
    {
        string roster = string.Join(", ", room.Enemies.Select(e => e.Name));
        string hazards = string.Join(", ", room.Hazards.Select(h => Dungeon.Describe(h).Name));
        return hazards.Length == 0 ? roster : $"{roster} · {hazards}";
    }

    public static Choice Encounter(Campaign run, string name, string detail, Decision.Encounter order,
        string? warning = null, Dungeon? room = null)
    {
        CampSite? site = room?.Route == Route.Secret ? CampSite.Well : null;
        if (run.Rules.HasGoal) return new(name, detail, Order: order, Confirmation: warning) { Hall = room, Site = site };
        Prayer[] options = [Prayer.None, .. Prayers.All.Where(p => run.Hero.Count(p) > 0)];
        return Choice.Cycle(options, 0, "Выбрать молитву", prayer =>
        {
            var cost = prayer == Prayer.None ? "" : $"Потратить молитву «{Prayers.Name(prayer)}»? В запасе {run.Hero.Count(prayer)}. При входе вы потратите её, даже если она не сработает.";
            var confirm = prayer == Prayer.None ? warning : $"{warning} {cost}".Trim();
            string selected = options.Length == 1 ? "" : $"{Prayers.Name(prayer)}. ";
            return new(name, selected + detail, Order: order.WithPrayer(prayer), Confirmation: confirm) { Hall = room, Site = site };
        });
    }

    private static Node Rule(ContractKind kind) => kind switch
    {
        ContractKind.Pilgrimage => new("Три тропы", "Три победы в трёх разных залах."),
        ContractKind.Abstinence => new("Сухая чаша", $"Без фляги. После действий и ран оставляйте минимум {EchoContract.LifePercent}% жизни."),
        ContractKind.Haste => new("До звона", $"Три победы за {EchoContract.TurnLimit} тактов."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static string Progress(EchoContract contract) =>
        $"{Rule(contract.Kind).Name} · Побед {contract.Wins}/{EchoContract.Rooms}" +
        (contract.Kind == ContractKind.Haste ? $" · Тактов {contract.Turns}/{EchoContract.TurnLimit}" : "");

    private static Sheet Contracts(Campaign run) =>
        new(Screen.Contracts, "Контракты", Enum.GetValues<ContractKind>().Select(kind =>
        {
            var rule = Rule(kind);
            return new Choice(rule.Name, rule.Effect, Open: () => new Sheet(Screen.Contracts, rule.Name,
                EchoContract.Options(kind).Select(order =>
                {
                    var item = run.Offer(order)!.Reward;
                    string cost = $"Подписать «{rule.Name}» за {EchoContract.Price} осколка? {rule.Effect}";
                    return new Choice($"{EquipmentMenu.SlotName(order.Slot)} · {item.BaseName}",
                        $"{rule.Effect} {EquipmentMenu.Fit(run.Hero, item, order.Slot)}",
                        EquipmentMenu.Shortfall(run.Hero.Shards, EchoContract.Price, "осколков"), order, Confirmation: cost)
                    { Fitting = new(run.Hero, item, order.Slot, $"{rule.Effect} · {EchoContract.Price} оск.") };
                }).ToArray()));
        }).ToArray());

    public static string Cargo(Rewards rewards) =>
        $"Золото {rewards.Gold} · Осколки {rewards.Shards} · Вещи {rewards.Drops.Length} · " +
        $"Страницы {rewards.Trophies.Length} · Эссенции {rewards.Essences.Length}";

    public static Choice[] RewardsFor(Campaign run, Rewards reward)
    {
        var detail = run.Atlas != null
            ? $"{Cargo(reward)}. Чтобы сохранить добычу, заберите её на развилке или победите правителя."
            : $"Золото +{reward.Gold} (всего {run.Hero.Gold}) · Опыт +{reward.Experience} · Осколки +{reward.Shards}.";
        if (run.LastTurn?.Next.Contract is { } contract && !contract.Active)
            detail += contract.Fulfilled ? " Контракт выполнен." : " Контракт сорван.";
        return [new("Продолжить", detail), .. Contents(reward)];
    }

    public static IEnumerable<Choice> Contents(Rewards rewards)
    {
        foreach (var item in rewards.Drops) yield return new(item.Name, EquipmentMenu.ItemInfo(item));
        foreach (var skill in rewards.Trophies) yield return new(Skill.Get(skill).Name, Skill.Get(skill).Description);
        foreach (var essence in Essence.All)
        {
            int amount = rewards.Essences.Count(type => type == essence.Type);
            if (amount > 0) yield return new($"{essence.Name} ×{amount}", "Эссенция для направленной замены свойства и закалки.");
        }
    }
}

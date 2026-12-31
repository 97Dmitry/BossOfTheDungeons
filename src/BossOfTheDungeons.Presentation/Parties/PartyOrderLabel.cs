namespace BossOfTheDungeons.Presentation.Parties;

public static class PartyOrderLabel
{
    public static string Describe(Decision order, bool echo) => order switch
    {
        Decision.Enter entry => Dungeon.Describe(entry.Route, echo ? Dungeon.CampaignDepth + 1 : 1).Name,
        Decision.EnterEcho => "Войти в Эхо",
        Decision.OpenAtlas => "Открыть Атлас",
        Decision.Venture trip => Atlas.Describe(trip.District).Name + (trip.Peril ? " · Пролом" : " · Дозор"),
        Decision.Trial trial => $"Испытание · {Atlas.Describe(trial.District).Name}",
        Decision.Extract => "Вернуться с добычей",
        Decision.LearnAtlas choice => AtlasScreen.TalentName(choice.Talent),
        Decision.RefundAtlas => "Сброс дерева Атласа",
        Decision.Sign contract => $"Контракт «{ContractScreen.Name(contract.Kind)}»",
        Decision.Cache cache => cache.Open ? "Осмотреть тайник" : "Пройти мимо тайника",
        Decision.Bargain deal => deal.Accept ? "Обмен с путником" : "Отказаться от обмена",
        Decision.Testimony answer => GateStory.Label(answer),
        Decision.Rest => "Отдых",
        Decision.BuyPrayer purchase => $"Покупка · {Prayers.Name(purchase.Prayer)}",
        Decision.BuyRescue purchase => $"Покупка · {Rescues.Name(purchase.Item)}",
        Decision.BuySkill purchase => $"Покупка · {Skill.Get(purchase.Skill).Name}",
        Decision.Buy => "Купить вещь",
        Decision.Trade trade => trade.Salvage ? "Разобрать вещь" : "Продать вещь",
        Decision.SetSkill choice => $"На панель · {Skill.Get(choice.Skill).Name}",
        Decision.SwitchSkills => "Смена набора",
        Decision.Link link => $"{Skill.Get(link.Skill).Name} + {Skill.Describe(link.Support).Name}",
        Decision.Unlink link => $"Снять · {Skill.Describe(link.Support).Name}",
        Decision.Shape shape => $"{Skill.Get(shape.Skill).Name} · {Facets.Describe(shape.Facet).Name}",
        Decision.Attune choice => Auras.Describe(choice.Aura).Name,
        Decision.Learn choice => Talents.Describe(choice.Talent).Name,
        Decision.Specialize choice => Talents.Describe(choice.Path).Name,
        Decision.Train choice => PathTalents.Describe(choice.Choice).Name,
        Decision.Refund => "Сброс общих талантов",
        Decision.RefundPath => "Сброс талантов подкласса",
        Decision.Carry choice => Keepsakes.Describe(choice.Keepsake).Name,
        Decision.Infuse choice => Infusions.Describe(choice.Infusion).Name,
        Decision.Equip equip => $"Надеть вещь · {Labels.SlotName(equip.Slot)}",
        Decision.Unequip remove => $"Снять вещь · {Labels.SlotName(remove.Slot)}",
        Decision.Forge { Replace: null } => "Добавить свойство",
        Decision.Forge => "Перековать свойство",
        Decision.Transfer => "Перенести свойство",
        Decision.Refine => "Заменить тип урона",
        Decision.Temper => "Закалить вещь",
        Decision.Inscribe rune => $"Нанести руну · {Sigils.Describe(rune.Sigil).Name}",
        Decision.Act turn => Labels.ActionName(turn.Command),
        _ => throw new ArgumentOutOfRangeException(nameof(order))
    };
}

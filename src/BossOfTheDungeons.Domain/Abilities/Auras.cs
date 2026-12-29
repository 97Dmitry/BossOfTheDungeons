namespace BossOfTheDungeons.Domain.Abilities;

public enum Aura { None, Ward, Ember, Miasma, Resonance, Challenge }

public sealed record AuraRule(string Name, int Reserve, string Effect);

public static class Auras
{
    public const int UnlockLevel = 3;

    private static readonly ImmutableArray<Aura> Party = [.. Enum.GetValues<Aura>()];
    private static readonly ImmutableArray<Aura> Solo = [.. Party.Where(aura => aura != Aura.Challenge)];
    public static ImmutableArray<Aura> For(bool inParty) => inParty ? Party : Solo;

    public static AuraRule Describe(Aura aura) => aura switch
    {
        Aura.None => new("Без ауры", 0, "Вся мана доступна для приёмов."),
        Aura.Ward => new("Оплот", 2, "Защита даёт барьер в 8% здоровья перед ответом врагов. Предел — половина здоровья."),
        Aura.Ember => new("Красный уголь", 2, "Удары по кровоточащей цели поджигают её. Не работает с Жестокостью."),
        Aura.Miasma => new("Миазмы", 3, "+30% к урону состояний: яд, поджог и кровотечение."),
        Aura.Resonance => new("Камертон", 2, "Перед оплатой реакции восстанавливает 2 маны, даже если их всё ещё не хватает."),
        Aura.Challenge => new("Вызов", 3, "При входе провоцирует восприимчивых врагов на одно их действие. На весь отряд допустим один носитель."),
        _ => throw new ArgumentOutOfRangeException(nameof(aura))
    };
}

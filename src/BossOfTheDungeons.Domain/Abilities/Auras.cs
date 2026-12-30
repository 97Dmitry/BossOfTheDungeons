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
        Aura.Ward => new("Оплот", 2, "При защите вы получаете барьер на 8% здоровья до реакции. Предел — половина здоровья."),
        Aura.Ember => new("Красный уголь", 2, "Удары по кровоточащей цели поджигают её, если у умения нет «Жестокости»."),
        Aura.Miasma => new("Миазмы", 3, "+30% к урону от яда, поджога и кровотечения."),
        Aura.Resonance => new("Камертон", 2, "До проверки цены реакции вы получаете 2 маны. Если её всё равно мало, реакция не сработает."),
        Aura.Challenge => new("Вызов", 3, "В начале боя провоцирует врагов без иммунитета на одно действие каждого. Только один герой в отряде может включить эту ауру."),
        _ => throw new ArgumentOutOfRangeException(nameof(aura))
    };
}

namespace BossOfTheDungeons.Domain.Campaigns;

public enum RunMode { Normal, Challenge, OneLife }
public enum ChallengeId { None, NoFlask, SelfReliant }

public readonly record struct RunRules(RunMode Mode, ChallengeId Challenge = ChallengeId.None)
{
    public bool Valid => (Mode, Challenge) is
        (RunMode.Normal or RunMode.OneLife, ChallengeId.None) or
        (RunMode.Challenge, ChallengeId.NoFlask or ChallengeId.SelfReliant);
    public bool NoFlask => Mode == RunMode.Challenge && Challenge == ChallengeId.NoFlask;
    public bool SelfReliant => Mode == RunMode.Challenge && Challenge == ChallengeId.SelfReliant;
    public bool OneLife => Mode == RunMode.OneLife;
    public bool HasGoal => Mode != RunMode.Normal;

    public string Name => this switch
    {
        { NoFlask: true } => "Без фляги",
        { SelfReliant: true } => "Своими руками",
        { OneLife: true } => "Одна жизнь",
        _ => "Обычный поход"
    };

    public string Goal => this switch
    {
        { NoFlask: true } => "Победить хранителя 16-го этажа",
        { SelfReliant: true } => "Пройти 24-й этаж",
        { OneLife: true } => "Взять первую корону Атласа",
        _ => "Пройти кампанию"
    };
}

namespace BossOfTheDungeons.Domain.Campaigns;

// All state transitions go through Campaign.Play. Only successful decisions become history.
public abstract record Decision
{
    public abstract record Encounter : Decision
    {
        public Prayer Prayer { get; init; }
    }

    public Prayer ChosenPrayer => this is Encounter entry ? entry.Prayer : Prayer.None;
    public Decision WithPrayer(Prayer prayer) => this is Encounter entry
        ? entry with { Prayer = prayer }
        : throw new InvalidOperationException("Молитву выбирают при входе в бой.");

    public sealed record BuyPrayer(Prayer Prayer) : Decision;
    public sealed record Enter(Route Route) : Encounter;
    public sealed record Act(Command Command) : Decision;
    public sealed record EnterEcho : Decision;
    public sealed record OpenAtlas : Decision;
    public sealed record Venture(District District, bool Peril, AtlasRoute? Route = null) : Encounter;
    public sealed record LearnAtlas(AtlasTalent Talent) : Decision;
    public sealed record RefundAtlas : Decision;
    public sealed record Trial(District District) : Encounter;
    public sealed record Extract : Decision;
    public sealed record Carry(Keepsake Keepsake) : Decision;
    public sealed record Sign(ContractKind Kind, Slot Slot, WeaponItemTypeEnum? Weapon = null) : Decision;
    public sealed record Rest : Decision;
    public sealed record Cache(bool Open) : Decision;
    public sealed record Bargain(bool Accept) : Decision;
    public sealed record Testimony(StoryChapter Chapter, StoryChoice Choice) : Decision;
    public sealed record Infuse(Infusion Infusion) : Decision;
    public sealed record Learn(Talent Talent) : Decision;
    public sealed record Refund : Decision;
    public sealed record Specialize(Ascendancy Path) : Decision;
    public sealed record Train(Discipline Choice) : Decision;
    public sealed record RefundPath : Decision;
    public sealed record Inscribe(int Index, Sigil Sigil) : Decision;
    public sealed record SwitchSkills : Decision;
    public sealed record SetSkill(int Index, SkillId Skill) : Decision;
    public sealed record Shape(SkillId Skill, Facet Facet) : Decision;
    public sealed record Attune(Aura Aura) : Decision;
    public sealed record Link(Support Support, SkillId Skill) : Decision;
    public sealed record Unlink(Support Support) : Decision;
    public sealed record BuyRescue(Rescue Item) : Decision;
    public sealed record Buy(int Index) : Decision;
    public sealed record BuySkill(SkillId Skill) : Decision;
    public sealed record Trade(int Index, bool Salvage) : Decision;
    public sealed record Equip(int Index, Slot Slot) : Decision;
    public sealed record Unequip(Slot Slot) : Decision;
    public sealed record Forge(int Index, int? Replace = null) : Decision;
    public sealed record Refine(int Index, int Affix, DamageType Damage) : Decision;
    public sealed record Temper(int Index, int Affix) : Decision;
    public sealed record Transfer(int Index, int Donor, int Source, int? Replace) : Decision;
}

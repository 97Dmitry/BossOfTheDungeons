namespace BossOfTheDungeons.Skills;

// A support can be linked once in each set. Only the active set participates in combat.
public sealed class SkillSet
{
    private readonly List<SkillId> _skills;
    private readonly Dictionary<Support, SkillId> _links = [];
    public const int UnlockLevel = 4;
    public int Number { get; }
    public IReadOnlyList<SkillId> Skills { get; }
    public IReadOnlyDictionary<Support, SkillId> Links { get; }

    internal SkillSet(int number, IEnumerable<SkillId> skills)
    {
        Number = number;
        _skills = [.. skills];
        Skills = _skills.AsReadOnly();
        Links = new ReadOnlyDictionary<Support, SkillId>(_links);
    }

    internal SkillSet CreateReserve()
    {
        var reserve = new SkillSet(2, Skills);
        foreach (var (support, skill) in Links) reserve._links.Add(support, skill);
        return reserve;
    }

    public Support[] Supports(SkillId skill) =>
        Links.Where(pair => pair.Value == skill).Select(pair => pair.Key).ToArray();

    internal bool SetSkill(Character hero, int index, SkillId skill)
    {
        if (index < 0 || index >= hero.SkillSlots || index > Skills.Count || Skills.Contains(skill) ||
            !Skill.Available(hero.Level).Contains(skill)) return false;
        if (index == Skills.Count) _skills.Add(skill);
        else
        {
            foreach (var support in Supports(Skills[index])) _links.Remove(support);
            _skills[index] = skill;
        }
        return true;
    }

    internal bool Link(Character hero, Support support, SkillId skill)
    {
        var current = Supports(skill);
        if (!Skills.Contains(skill) || current.Length >= hero.LinkSlots ||
            !Skill.Compatible(support, skill, current, hero.Level)) return false;
        Unlink(support, hero.Level);
        _links[support] = skill;
        return true;
    }

    internal bool Unlink(Support support, int level)
    {
        if (!_links.Remove(support, out var skill)) return false;
        // Rot may depend on a burn supplied by Kindling.
        if (support == Support.Kindling && Supports(skill).Contains(Support.Rot) &&
            !Skill.Compatible(Support.Rot, skill, [], level)) _links.Remove(Support.Rot);
        return true;
    }
}

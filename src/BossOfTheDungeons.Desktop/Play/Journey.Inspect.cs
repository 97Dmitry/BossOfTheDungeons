using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Battles;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    public void Inspect()
    {
        if (Exiting) return;
        if (Screen == Screen.Inspect) { Back(); return; }
        if (Screen != Screen.Battle) return;
        _beforeLog = (Screen, Selected);
        var battle = Orders!.Battle;
        var notes = EnemyInspection.Describe(battle, Target, Orders.Combat.Stats, Orders.Hero.Has(Discipline.Providence));
        var entries = notes.GroupBy(n => n.Heading)
            .SelectMany(group =>
            {
                var details = group.Select(n => n.Description).Where(s => s != group.Key).ToList();
                var parts = new List<Choice>();
                string text = "";
                foreach (string line in details)
                {
                    if (text.Length + line.Length > 300 && text.Length != 0)
                    {
                        parts.Add(new(group.Key, text));
                        text = "";
                    }
                    text += (text.Length == 0 ? "" : " ") + line;
                }
                parts.Add(new(group.Key, text.Length > 0 ? text : group.Key));
                return parts;
            });
        Show(Screen.Inspect, battle.Enemies[Target].Name, entries.ToArray());
    }
}

namespace BossOfTheDungeons.Presentation.Parties;

internal static class PartyLobbyView
{
    public static Page Build(PartyCampaign run)
    {
        var options = new List<Option>();
        var pages = new List<Panel>();
        var rules = new Panel
        {
            { "У каждого своя добыча. Опыт для всех.", Tone.Teal },
            "Штраф за Печать — до конца похода.",
            { "Гибель всех без возврата — поражение.", Tone.Red },
            "Искра поднимает героя в бою с 25% жизни. Между боями Печать снижает характеристики и возвращает героя с 50% нового запаса жизни.",
            "Если до боя выбрать молитву «О возврате», при поражении отряд вернётся к выбору боя.",
            "Файл похода остаётся у хоста.",
            "Все подтвердили состав отряда."
        };
        for (int i = 0; i < run.Roster.Count; i++)
        {
            var member = run.Roster[i];
            string identity = $"{member.Name} · {Labels.Class(member.Class)}";
            options.Add(new($"Герой {i + 1} {identity}", "готов", Tone.Teal, Marker: "·"));
            var panel = new Panel { { $"Герой {i + 1} · {identity}", Tone.Gold } };
            panel.AddRange(rules);
            pages.Add(panel);
        }
        return new Page("Состав отряда", options, i => pages[i])
        {
            Header = new Panel
            {
                { $"Хост · Герой 1   {Labels.Seed(run.Seed, compact: true)}", Tone.Copper },
                { $"Готовы {run.Roster.Count}/{run.Roster.Count}", Tone.Teal }
            }
        };
    }
}

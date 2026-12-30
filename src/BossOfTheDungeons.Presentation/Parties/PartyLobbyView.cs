namespace BossOfTheDungeons.Presentation.Parties;

internal static class PartyLobbyView
{
    public static Page Build(PartyLobby lobby, int viewer, bool readOnly = false)
    {
        bool voting = !readOnly && lobby.Campaign == null;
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
            lobby.Campaign == null ? "Начать можно, когда все подтвердят состав." : "Все подтвердили состав отряда."
        };
        if (voting)
        {
            string? wait = lobby.Roster.Contains(null) ? "Дождитесь, пока все выберут героев." : null;
            options.Add(new("Подтвердить", "", Tone.Green, lobby.Confirmed[viewer] ? "Вы уже подтвердили состав." : wait));
            options.Add(new("Отказаться", "", Tone.Red, wait));
            pages.Add(rules);
            var decline = new Panel { { "Отказ сбросит все подтверждения.", Tone.Copper } };
            decline.AddRange(rules);
            pages.Add(decline);
        }
        for (int i = 0; i < lobby.Roster.Count; i++)
        {
            var member = lobby.Roster[i];
            string identity = member == null ? "Свободно" : $"{member.Name} · {Labels.Class(member.Class)}";
            string status = member == null ? "" : lobby.Confirmed[i] ? "готов" : "ждём";
            options.Add(new($"Герой {i + 1} {identity}", status, Tone.Teal, voting ? "Просмотр места" : null, "·"));
            var panel = new Panel { { $"Герой {i + 1} · {identity}", Tone.Gold } };
            panel.AddRange(rules);
            pages.Add(panel);
        }
        return new Page(voting ? $"Состав отряда · №{lobby.Revision}" : "Состав отряда", options, i => pages[i])
        {
            Header = new Panel
            {
                { $"Хост · Герой 1   {Labels.Seed(lobby.Seed, compact: true)}", Tone.Copper },
                { $"Вы · Герой {viewer + 1}   Готовы {lobby.Confirmed.Count(c => c)}/{lobby.Roster.Count}", Tone.Teal }
            }
        };
    }
}

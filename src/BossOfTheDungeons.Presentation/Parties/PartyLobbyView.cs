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
            { "Находки личные. Опыт получают все.", Tone.Teal },
            "Штраф Печати до конца похода.",
            { "Все пали без возврата — поражение.", Tone.Red },
            "Искра поднимает в бою с 25% жизни. Печать после боя даёт 50% нового запаса жизни и снижает характеристики.",
            "При гибели всех спасает молитва о возврате.",
            "Сохранение хранит хост.",
            lobby.Campaign == null ? "Для старта нужно согласие всех." : "Все подтвердили состав отряда."
        };
        if (voting)
        {
            string? wait = lobby.Roster.Contains(null) ? "Сначала каждый выбирает героя." : null;
            options.Add(new("Подтвердить", "", Tone.Green, lobby.Confirmed[viewer] ? "Голос учтён." : wait));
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

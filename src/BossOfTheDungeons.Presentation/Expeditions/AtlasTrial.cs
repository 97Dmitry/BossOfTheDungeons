namespace BossOfTheDungeons.Presentation.Expeditions;

internal sealed partial class AtlasScreen
{
    private Panel TrialOverview() => new()
    {
        { City.TrialComplete ? "Испытание пройдено · повтор" : "Испытание четырёх правителей", Tone.Violet },
        "Вас ждут четыре боя в Проломе. Выберите, в каком порядке сразиться с тремя правителями. Последним выйдет Именник. На каждый бой у вас один срыв.",
        $"У правителей +{Atlas.TrialLifeBonus}% жизни и +{Atlas.TrialPowerBonus}% силы. Их жизнь и сила растут с каждой победой в испытании. Печати круга на них не влияют.",
        $"Между боями вы восстановите {Atlas.Recovery}% жизни. Потраченные заряды фляги не вернутся. Можно сменить набор или уйти с добычей.",
        "Вход бесплатный. Дерево и опасности карты не действуют. Печати, короны и время круга сохраняются.",
        "Enter — сравнить соперников."
    };

    private bool Trial()
    {
        var orders = Districts.Where(City.CanChallenge).Select(id => new Decision.Trial(id)).ToArray();
        int selected = 0;
        while (!Menu.Exiting)
        {
            var rooms = orders.Select(order => Run.Scout(order)!).ToArray();
            var options = orders.Select(order => new Option(Ruler(order.District), Color: Tone.Violet)).ToList();
            if (City.InTrial) AddRest(options);
            var visit = rooms[0].Visit!;
            var header = ExpeditionHeader(visit);
            if (!visit.Final) header.Add("Четвёртый бой · Именник", Tone.Copper);
            var page = new Page($"Испытание {visit.Position} · Пролом", options, i =>
                i < rooms.Length ? Preview(rooms[i]) : RestDetails(i - rooms.Length))
            {
                Tag = "ЧЕТЫРЕ ПРАВИТЕЛЯ",
                Header = header,
                Aside = i => i < rooms.Length ? Illustrations.Target(rooms[i].Enemies[0]) : Illustrations.Camp(session.Hero)
            };
            selected = Menu.Choose(page, selected);
            if (selected < 0) return false;
            if (selected < orders.Length ? Enter(orders[selected]) : Rest(selected - orders.Length)) return true;
        }
        return false;
    }

    private static void TrialDetails(Panel panel, Crossing visit)
    {
        if (!visit.TrialOrder.IsEmpty)
            panel.Add($"Побеждены: {string.Join(" → ", visit.TrialOrder.Select(Ruler))}", Tone.Violet);
        panel.Add($"Правители · жизнь +{Atlas.TrialLifeBonus}% · сила +{Atlas.TrialPowerBonus}%. Каждая победа усиливает следующих правителей. Печати круга на них не влияют.", Tone.Ember);
        panel.Hint("Один срыв на бой.");
        if (visit.Final)
        {
            panel.Add("Победа даст отметку о прохождении испытания.", Tone.Gold);
            return;
        }
        panel.Add($"После победы +{Atlas.Recovery}% жизни. Заряды фляги не пополнятся.", Tone.Teal);
        panel.Hint(AlarmRule);
        panel.Hint("Если уйдёте, заберёте добычу. Испытание придётся начать заново.");
    }
}

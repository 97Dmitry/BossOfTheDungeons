namespace BossOfTheDungeons.Presentation.Parties.Board;

public sealed partial class PartyBoard
{
    public (string[] Lines, MenuChoice[] Choices) Present(IEnumerable<RoomSection> sections)
    {
        List<string> lines = [];
        List<MenuChoice> choices = [];
        void Option(string? key, string label)
        {
            if (key != null) choices.Add(new(key, label));
        }

        foreach (var section in sections)
        {
            switch (section)
            {
                case RoomSection.Warning warning:
                    if (warning.Stopped) lines.Add("Игра остановлена. Проверьте целостность файла сохранения.");
                    if (warning.Message != null) lines.Add(warning.Message);
                    break;
                case RoomSection.Admission admission:
                    string name = DescribeMember(admission.Member);
                    lines.Add($"Заявка {admission.Code} · {name}. Сверьте код с другом.");
                    Option(admission.Allow, $"Допустить {admission.Code} · {name}");
                    Option(admission.Deny, $"Отклонить {admission.Code}");
                    break;
                case RoomSection.Lobby lobby:
                    lines.Add("Сбор отряда. Сохранение у хоста.");
                    lines.Add("При передаче хоста новый владелец получит сид и историю решений всех героев, включая покупки и награды.");
                    lines.Add("Находки личные. Опыт общий. При гибели всех без возврата поход окончен.");
                    for (int i = 0; i < lobby.Roster.Count; i++)
                    {
                        string who = lobby.Roster[i] is { } member ? DescribeMember(member) : "свободно";
                        lines.Add($"{i + 1}. {who}" + (lobby.Confirmed[i] ? " · готов" : ""));
                    }
                    Option(lobby.Ready, "Подтвердить состав");
                    Option(lobby.Reset, "Снять готовность");
                    break;
                case RoomSection.Host host:
                    lines.Add($"Хост · {host.Name} · поколение {host.Generation} · поход {host.Attempt:N}");
                    break;
                case RoomSection.Applied applied:
                    lines.Add($"Принято · {applied.Actor} · ревизия {applied.Revision}" +
                        (applied.Action == null ? "" : $" · {applied.Action}"));
                    break;
                case RoomSection.Field field:
                    lines.AddRange(field.Lines);
                    foreach (string absent in field.Absent) lines.Add($"{absent} · нет связи");
                    break;
                case RoomSection.Pause pause:
                    lines.Add("Пауза. Нужны связь и согласие всех живых.");
                    foreach (string ready in pause.Ready) lines.Add($"{ready} · готов продолжить");
                    Option(pause.Resume, "Продолжить поход");
                    break;
                case RoomSection.Vote vote:
                    Option(vote.Confirm, "Подтвердить предложение");
                    Option(vote.Decline, "Отменить предложение");
                    break;
                case RoomSection.Actions actions:
                    Option(actions.Back, "Назад в лагерь");
                    choices.AddRange(actions.Sections);
                    Option(actions.PreviousPage, "Сумка · новее");
                    Option(actions.NextPage, "Сумка · старее");
                    choices.AddRange(actions.Choices);
                    break;
                case RoomSection.TransferTargets transfer:
                    // Keep the transfer controls on the first page in line mode.
                    int position = Math.Min(choices.Count, 9 - transfer.Targets.Length);
                    choices.InsertRange(position, transfer.Targets.Select(t => new MenuChoice(t.Key, $"Передать хост · {t.Name}")));
                    break;
                case RoomSection.Offering offer:
                    lines.Add($"Пауза. Передача хоста · {offer.Name} · ревизия {offer.Revision}.");
                    lines.Add("Получатель увидит имена, сид и всю историю решений, включая покупки и награды.");
                    Option(offer.Receive, "Принять хост и хранить журнал");
                    Option(offer.Cancel, "Отменить передачу");
                    break;
                case RoomSection.Transferred transferred:
                    lines.Add($"Передано · {transferred.Name} · поколение {transferred.Generation}. Игра здесь закрыта.");
                    lines.Add("При обрыве повторите доставку с этим же файлом. Для игры получите новое приглашение.");
                    Option(transferred.Recover, "Повторить доставку разрешения");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(sections));
            }
        }
        return ([.. lines], [.. choices]);
    }

    private static string DescribeMember(PartyMember member) => $"{member.Name} · {Archetypes.For(member.Class).Name}";
}

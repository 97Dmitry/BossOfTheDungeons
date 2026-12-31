using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Presentation.Campaigns;
using BossOfTheDungeons.Presentation.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;

namespace BossOfTheDungeons.Cli.Multiplayer;

internal static partial class NetworkGame
{
    private static async Task<int> PlayAsGuestAsync(PartyTerminal terminal, Uri address, string? recovery, CancellationToken token, HallPack? pack)
    {
        if (RelayAddress.TryParse(address, true, out var relay))
            Console.WriteLine($"{RelayPrivacyNotice} Адрес оператора {relay.Origin}");
        string pin = Ask("Сверьте с другом отпечаток хоста по другому каналу связи. Введите 64 знака после SHA-256.", token) ?? "";
        if (pin.Length != 64 || !pin.All(Uri.IsHexDigit)) return Error("Введите ровно 64 знака отпечатка без подписи SHA-256.");

        if (pack == null) Console.WriteLine(HostSaveNotice);
        var existing = recovery == null ? null : new SaveStore(recovery);
        using var session = existing?.OpenSession();
        var copy = existing?.ReadNetwork();
        if (recovery != null && (copy?.Transfer == null || copy.Status == HostStatus.Transferred))
            return Error("После --recover укажите файл, полученный при передаче хоста.");
        var hero = copy == null ? ChooseHero(token) : copy.Roster[copy.Transfer!.To];
        if (hero == null) return Error("Проверьте имя и номер класса.");
        for (int attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                terminal.NewConnection();
                using var shutdown = token.Register(terminal.Closed);
                await using var client = await PartyClient.ConnectAsync(address, pin, terminal.Update, terminal.Closed, token);
                var result = await client.JoinAsync(new(hero.Name, hero.Class, Ticket: terminal.Current?.Ticket,
                    Seen: terminal.Current?.Revision ?? 0, Recovery: copy?.Transfer, Mod: pack == null ? null : ModStamp.From(pack)));
                if (!result.Accepted) return Error(ConsoleGame.SafeText(result.Message));
                Console.WriteLine(ConsoleGame.SafeText(result.Message));
                if (result.State != null) terminal.Update(result.State);
                attempt = 0;
                while (await terminal.Play(client.SendAsync))
                {
                    if (!terminal.Receiving) return 0;
                    if (pack != null) return Error("Передача хоста в мастерской недоступна.");
                    var view = terminal.Current!;
                    int? code = await AcceptHandoffAsync(terminal, client, view, existing, copy, token);
                    if (code != null) return code.Value;
                    if (view.Offer is { } offered)
                    {
                        var cancel = await client.SendAsync(new(view.Attempt, view.Generation, view.Revision,
                            Guid.NewGuid(), $"cancel-{offered.Id:N}"));
                        if (cancel.State != null) terminal.Update(cancel.State);
                    }
                    else return 0;
                }
            }
            catch (Exception error) when (PartyClient.ConnectionError(error) && terminal.Current?.Ticket != null && attempt < 4) { }
            token.ThrowIfCancellationRequested();
            terminal.ShowUncertain();
            if (terminal.Current?.Transferred == true)
                return Error("Хост сменился. Попросите у него новое приглашение. Если вы ждёте разрешения стать хостом, подключитесь к прежнему хосту с --recover ФАЙЛ.");
            if (terminal.Current?.Ticket == null || attempt >= 4)
                return Error("Связь прервалась. Подключитесь заново и сверьте код с хостом.");
            Console.WriteLine("Связь потеряна. Пробуем вернуть ваше место. Игра не отправит команду повторно.");
            await Task.Delay(TimeSpan.FromSeconds(attempt + 1), token);
        }
    }

    private static async Task<int?> AcceptHandoffAsync(PartyTerminal terminal, PartyClient client, RoomView view,
        SaveStore? existing, NetworkJournal? copy, CancellationToken token)
    {
        var stamp = ReceiveHandoff.Match(view, copy);
        if (stamp == null)
            return Error("Данные передачи не совпали. Сверьте с хостом поход, поколение и место получателя.");
        Console.WriteLine($"Передача · место {stamp.To + 1} · ревизия {stamp.Revision} · поколение {stamp.Generation}");
        if (!Confirm("Стать хостом? На вашем компьютере будет храниться поход. Остальные игроки подключатся к вам.", token)) return null;

        ReceiveHandoff? handoff = null;
        try
        {
            var store = existing;
            if (store == null)
            {
                var path = Ask("Укажите путь к новому файлу отряда. Enter · отказаться от передачи.", token);
                if (string.IsNullOrEmpty(path)) return null;
                store = new SaveStore(path);
            }
            using var session = existing == null ? store.OpenSession() : null;
            if (existing == null && Path.Exists(store.Location))
            {
                Console.WriteLine("Путь уже занят. Для передачи выберите новое имя файла.");
                return null;
            }
            CheckPartySavePath(store);
            if (SelectHost(token) is not { } address) return null;
            await using var next = await OpenHostAsync(address, token);
            if (next == null) return null;
            handoff = new ReceiveHandoff(store, NetworkJournalJson.Instance, client);
            copy = await handoff.PrepareAsync(stamp, copy, token);
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            Console.WriteLine("Копия проверена. Запрашиваем разрешение прежнего хоста.");
            if (!await handoff.ActivateAsync(copy, token))
                return Error("Разрешение не получено. Сохраните копию и уточните у прежнего хоста, завершилась ли передача. Начать игру с этой копией пока нельзя.");
            if (handoff.ArchiveFailed) Console.WriteLine(ArchiveWarning);
            Console.WriteLine($"Хост принят · поколение {stamp.Generation}. Продолжайте поход с этим файлом.");
            bool acknowledged;
            try { acknowledged = await handoff.AcknowledgeAsync(); }
            catch (Exception error) when (PartyClient.ConnectionError(error)) { acknowledged = false; }
            if (!acknowledged)
                Console.WriteLine("Прежний хост мог не получить подтверждение. Продолжайте поход с новой копии.");
            await client.DisposeAsync();
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            return await HostCampaignAsync(terminal.ForHost(), next, store, null, null, null, token);
        }
        catch (Exception error) when (PartyClient.ConnectionError(error) || error is UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            if (handoff?.Activated == true) return Error("Вы уже стали хостом. Запустите игру с --host IP:ПОРТ --save ФАЙЛ, где ФАЙЛ — путь к новой копии.");
            if (handoff?.PermissionRequested == true) return Error("Не удалось подтвердить передачу. Откройте копию с --host IP:ПОРТ --save ФАЙЛ. Если она ждёт разрешения, подключитесь к прежнему хосту с --adr АДРЕС --recover ФАЙЛ.");
            Console.WriteLine("Передача прервалась до запроса разрешения. Проверьте адрес, свободное место на диске и целостность копии.");
            return null;
        }
    }
}

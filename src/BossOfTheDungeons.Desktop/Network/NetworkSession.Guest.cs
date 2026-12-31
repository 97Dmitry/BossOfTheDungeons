using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Infrastructure.Multiplayer.Client;
using BossOfTheDungeons.Infrastructure.Persistence;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;
using BossOfTheDungeons.Relay.Transport;

namespace BossOfTheDungeons.Desktop.Network;

internal sealed partial class NetworkSession
{
    private Guid? _unconfirmedRequestId;

    private async Task Guest(string invitation, string? recovery)
    {
        if (!Uri.TryCreate(invitation, UriKind.Absolute, out var address) || !PartyClient.IsValidAddress(address))
        {
            await Inform("Вставьте HTTPS-адрес из приглашения без команды запуска.");
            return;
        }
        string operatorNote = RelayAddress.TryParse(address, true, out var relay)
            ? $"{RelayPrivacy} Оператор {relay.Origin}." : _pack != null ? $"Мастерская · {_pack.Name}." : HandoffPrivacy;
        string pin = await Ask("Отпечаток SHA-256", "Попросите хоста передать 64 знака отпечатка по другому каналу. " + operatorNote,
            valid: s => s.Length == 64 && s.All(char.IsAsciiHexDigit),
            warning: "Вставьте 64 шестнадцатеричных знака без подписи SHA-256.");
        var store = recovery == null ? null : PartyStore(recovery);
        using var session = store?.OpenSession();
        var copy = store?.ReadNetwork();
        if (store != null && (copy?.Transfer == null || copy.Status == HostStatus.Transferred))
        {
            await Inform(RecoveryInstructions);
            return;
        }
        var hero = copy == null ? await Member() : copy.Roster[copy.Transfer!.To];
        RoomView? previous = null;
        for (int attempt = 0; ; attempt++)
        {
            if (attempt > 0) await Task.Delay(TimeSpan.FromSeconds(attempt), Token);
            else Wait("Подключаемся");
            var feed = new RoomFeed();
            try
            {
                await using var client = await PartyClient.ConnectAsync(address, pin, feed.Publish, feed.Close, Token);
                var join = await client.JoinAsync(new(hero.Name, hero.Class, Ticket: previous?.Ticket,
                    Seen: previous?.Revision ?? 0, Recovery: copy?.Transfer, Mod: _pack == null ? null : ModStamp.From(_pack)));
                if (!join.Accepted)
                {
                    await Inform(join.Message);
                    return;
                }
                if (join.State != null) feed.Publish(join.State);
                attempt = 0;
                if (!await Play(feed, client.SendAsync, pairing: join.Message,
                    receive: _pack != null ? null : view => Receive(client, view, store, copy))) return;
            }
            catch (Exception error) when (!Token.IsCancellationRequested && PartyClient.ConnectionError(error)) { }

            Token.ThrowIfCancellationRequested();
            previous = feed.Current.View ?? previous;
            if (previous?.Transferred == true)
            {
                await Inform("Хост сменился. Запросите у нового хоста приглашение, отдельно сверьте отпечаток.");
                return;
            }
            if (previous?.Ticket == null || attempt >= 4)
            {
                string receipt = _unconfirmedRequestId is { } id ? $" После подключения проверьте запрос {id:N}." : "";
                await Inform("Связь прервалась. Проверьте приглашение и отпечаток хоста." + receipt);
                return;
            }
            Wait("Возвращаем место в отряде");
        }
    }

    private async Task<bool> Receive(PartyClient client, RoomView view, SaveStore? existing, NetworkJournal? recovery)
    {
        var stamp = ReceiveHandoff.Match(view, recovery);
        if (stamp == null) return false;
        ReceiveHandoff? handoff = null;
        try
        {
            string note = $"Вы станете хостом и будете хранить историю отряда. Место {stamp.To + 1} · поколение {stamp.Generation}.";
            if (await Pick("Принять хост?", new("Отмена", note), new("Принять", note)) == 0) return false;
            var store = existing ?? PartyStore(await Ask("Новый файл отряда", "Укажите имя нового файла SQLite. Существующий файл заменить нельзя.", "received.sqlite"));
            using var session = existing == null ? store.OpenSession() : null;
            if (existing == null && Path.Exists(store.Location))
            {
                await Inform("Такой путь уже существует. Выберите другое имя для копии похода.");
                return false;
            }
            await using var next = await Open(await SelectAddress());
            Wait("Проверяем копию");
            handoff = new ReceiveHandoff(store, NetworkJournalJson.Instance, client);
            var copy = await handoff.PrepareAsync(stamp, recovery, Token);
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            Wait("Запрашиваем разрешение");
            if (!await handoff.ActivateAsync(copy, Token))
            {
                await Inform("Разрешение не получено. Уточните у прежнего хоста, завершилась ли передача.");
                return true;
            }
            try { await handoff.AcknowledgeAsync(); }
            catch (Exception error) when (PartyClient.ConnectionError(error)) { }
            await client.DisposeAsync();
            if (handoff.ArchiveFailed) await Inform(ArchiveWriteWarning);
            await Serve(next, store);
            return true;
        }
        catch (CancelPage) { return handoff?.PermissionRequested == true; }
        catch (Exception error) when (!Token.IsCancellationRequested && ConnectionError(error))
        {
            if (handoff?.Activated == true)
                await Inform("Передача завершена. Вы стали хостом. Откройте комнату с полученной копией.");
            else if (handoff?.PermissionRequested == true)
                await Inform("Откройте копию как хост. Если она ждёт разрешения, выберите «Восстановить передачу».");
            else await Inform("Передача прервалась до запроса разрешения. Проверьте имя файла и подключение.");
            return handoff?.PermissionRequested == true;
        }
    }
}

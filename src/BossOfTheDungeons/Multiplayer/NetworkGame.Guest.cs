using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Presentation.Campaigns;
using BossOfTheDungeons.Presentation.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;

namespace BossOfTheDungeons.Cli.Multiplayer;

internal static partial class NetworkGame
{
    private static async Task<int> Guest(PartyTerminal terminal, Uri address, string? recovery, CancellationToken token)
    {
        if (RelayAddress.TryParse(address, true, out var relay))
            Console.WriteLine($"{Privacy} Адрес оператора {relay.Origin}");
        string pin = Ask("Введите отпечаток SHA-256 с экрана хоста, сверив его по доверенному каналу.", token) ?? "";
        if (pin.Length != 64 || !pin.All(Uri.IsHexDigit)) return Error("Нужны 64 знака отпечатка SHA-256.");

        Console.WriteLine(Trust);
        var existing = recovery == null ? null : new SaveStore(recovery);
        using var session = existing?.OpenSession();
        var copy = existing?.ReadNetwork();
        if (recovery != null && (copy?.Transfer == null || copy.Status == HostStatus.Transferred))
            return Error("Нужна полученная копия передачи.");
        var hero = copy == null ? Choose(token) : copy.Roster[copy.Transfer!.To];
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
                    Seen: terminal.Current?.Revision ?? 0, Recovery: copy?.Transfer));
                if (!result.Accepted) return Error(ConsoleGame.SafeText(result.Message));
                Console.WriteLine(ConsoleGame.SafeText(result.Message));
                if (result.State != null) terminal.Update(result.State);
                attempt = 0;
                while (await terminal.Play(client.SendAsync))
                {
                    if (!terminal.Receiving) return 0;
                    var view = terminal.Current!;
                    int? code = await Receive(terminal, client, view, existing, copy, token);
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
                return Error("Хост сменился. Получите новое приглашение. Для повторной доставки используйте --recover.");
            if (terminal.Current?.Ticket == null || attempt >= 4)
                return Error("Соединение закрыто. Запросите новый допуск у хоста.");
            Console.WriteLine("Связь потеряна. Восстанавливаем место. Пропущенные действия не повторяются.");
            await Task.Delay(TimeSpan.FromSeconds(attempt + 1), token);
        }
    }

    private static async Task<int?> Receive(PartyTerminal terminal, PartyClient client, RoomView view,
        SaveStore? existing, NetworkJournal? copy, CancellationToken token)
    {
        var stamp = ReceiveHandoff.Match(view, copy);
        if (stamp == null)
            return Error("Поколение, поход или получатель не совпали.");
        Console.WriteLine($"Передача · место {stamp.To + 1} · ревизия {stamp.Revision} · поколение {stamp.Generation}");
        if (!Confirm("Готовы хранить историю отряда и принимать подключения?", token)) return null;

        ReceiveHandoff? handoff = null;
        try
        {
            var store = existing;
            if (store == null)
            {
                var path = Ask("Новая база отряда. Укажите путь к ещё не созданному каталогу или Enter для отказа.", token);
                if (string.IsNullOrEmpty(path)) return null;
                store = new SaveStore(path);
            }
            using var session = existing == null ? store.OpenSession() : null;
            if (existing == null && Path.Exists(store.Location))
            {
                Console.WriteLine("Путь занят. Отказ от передачи.");
                return null;
            }
            CheckPath(store);
            if (SelectHost(token) is not { } address) return null;
            await using var next = await Open(address, token);
            if (next == null) return null;
            handoff = new ReceiveHandoff(store, NetworkJournalJson.Instance, client);
            copy = await handoff.PrepareAsync(stamp, copy, token);
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            Console.WriteLine("Копия проверена. Запрашиваем разрешение прежнего хоста.");
            if (!await handoff.ActivateAsync(copy, token))
                return Error("Нет разрешения. Проверьте статус у прежнего хоста. Ожидающая копия не даёт права играть.");
            if (handoff.ArchiveFailed) Console.WriteLine(ArchiveWarning);
            Console.WriteLine($"Хост принят · поколение {stamp.Generation}. Сохраните этот каталог для продолжения.");
            bool acknowledged;
            try { acknowledged = await handoff.AcknowledgeAsync(); }
            catch (Exception error) when (PartyClient.ConnectionError(error)) { acknowledged = false; }
            if (!acknowledged)
                Console.WriteLine("Подтверждение могло потеряться. Прежняя база уже закрыта для игры.");
            await client.DisposeAsync();
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            return await Serve(terminal.ForHost(), next, store, null, null, null, token);
        }
        catch (Exception error) when (PartyClient.ConnectionError(error) || error is UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            if (handoff?.Activated == true) return Error("Запустите новый журнал через --host. Права уже переданы.");
            if (handoff?.PermissionRequested == true) return Error("Проверьте статус базы через --host. Если она ожидает передачи, повторите --adr АДРЕС --recover КАТАЛОГ с прежним хостом.");
            Console.WriteLine("Передача прервана до разрешения. Проверьте свободное место, адрес и целостность копии.");
            return null;
        }
    }
}

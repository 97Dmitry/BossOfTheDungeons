using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Network;

internal static partial class NetworkGame
{
    private static async Task<int> Guest(PartyTerminal terminal, Uri address, string? recovery, CancellationToken token)
    {
        string pin = "";
        if (QuickTunnel.IsPublicAddress(address))
        {
            if (!Confirm(Privacy + " Подключиться?", token)) return 0;
        }
        else
        {
            pin = Ask("Введите отпечаток SHA-256 с экрана хоста, сверив его по доверенному каналу.", token) ?? "";
            if (pin.Length != 64 || !pin.All(Uri.IsHexDigit)) return Error("Нужны 64 знака отпечатка SHA-256.");
        }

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
                if (!result.Accepted) return Error(Terminal.SafeText(result.Message));
                Console.WriteLine(Terminal.SafeText(result.Message));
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
            catch (Exception error) when (ConnectionError(error) && terminal.Current?.Ticket != null && attempt < 4) { }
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
        var stamp = copy?.Transfer ?? view.Offer;
        if (stamp == null || stamp.AttemptId != view.Attempt || stamp.Revision != view.Revision ||
            stamp.Generation != view.Generation + 1 || stamp.To != view.Seat || view.Transferred != (existing != null))
            return Error("Поколение, поход или получатель не совпали.");
        Console.WriteLine($"Передача · место {stamp.To + 1} · ревизия {stamp.Revision} · поколение {stamp.Generation}");
        if (!Confirm("Готовы хранить историю отряда и принимать подключения?", token)) return null;

        bool requested = false;
        bool activated = false;
        try
        {
            var store = existing;
            if (store == null)
            {
                var path = Ask("Новый файл отряда. Укажите свободный путь или Enter для отказа.", token);
                if (string.IsNullOrEmpty(path)) return null;
                store = new SaveStore(path);
            }
            using var session = existing == null ? store.OpenSession() : null;
            if (existing == null && File.Exists(store.FilePath))
            {
                Console.WriteLine("Файл занят. Отказ от передачи.");
                return null;
            }
            CheckPath(store);
            if (SelectHost(token) is not { } address) return null;
            await using var next = await Open(address, token);
            if (next == null) return null;
            if (copy == null)
            {
                copy = await client.DownloadAsync(stamp, token);
                store.CreateNetwork(copy);
                if (store.ReadNetwork()?.Digest != copy.Digest) throw new InvalidDataException();
            }
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            Console.WriteLine("Копия проверена. Запрашиваем разрешение прежнего хоста.");
            requested = true;
            if (await client.ReadyAsync(stamp) != stamp)
                return Error("Нет разрешения. Проверьте статус у прежнего хоста. Ожидающая копия не даёт права играть.");
            var active = copy.Activate(stamp);
            if (copy.Status == HostStatus.Waiting)
            {
                try { store.WriteNetwork(active); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    // A successful replace can be followed by an I/O failure.
                    // Read back under the same lock before deciding who owns it.
                    if (store.ReadNetwork()?.Digest != active.Digest) throw;
                }
            }
            if (store.ReadNetwork()?.Digest != active.Digest) throw new InvalidDataException();
            activated = true;
            Console.WriteLine($"Хост принят · поколение {active.Generation}. Сохраните этот файл для продолжения.");
            try { await client.AcknowledgeAsync(stamp); }
            catch (Exception error) when (ConnectionError(error))
            {
                Console.WriteLine("Подтверждение могло потеряться. Старый файл уже закрыт для игры.");
            }
            await client.DisposeAsync();
            if (next.Disconnected?.IsCompleted == true) throw new IOException();
            return await Serve(terminal.ForHost(), next, store, null, null, null, token);
        }
        catch (Exception error) when (ConnectionError(error) || error is UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            if (activated) return Error("Запустите новый журнал через --host. Права уже переданы.");
            if (requested) return Error("Проверьте статус файла через --host. Если он ожидает передачи, повторите --adr АДРЕС --recover ФАЙЛ с прежним хостом.");
            Console.WriteLine("Передача прервана до разрешения. Проверьте свободное место, адрес и целостность копии.");
            return null;
        }
    }
}

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using BossOfTheDungeons.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace BossOfTheDungeons.Network;

internal static partial class NetworkGame
{
    private const string Internet = "internet";
    private const string Privacy = "Тестовый туннель Cloudflare без гарантии связи. Оператор завершает TLS и может читать игровые данные.";
    private const string Trust = "Хост хранит единственный действующий файл. При передаче другой игрок получит имена, сид и всю историю решений, включая покупки и награды. При потере файла продолжить нельзя.";

    internal static bool ConnectionError(Exception error) => error is IOException or WebSocketException
        or HttpRequestException or SocketException or AuthenticationException or OperationCanceledException
        or HubException or InvalidOperationException or TimeoutException;

    private static string? Ask(string label, CancellationToken token = default)
    {
        Console.WriteLine(label);
        // Prompts run outside the fullscreen terminal. Ctrl+C must also
        // interrupt a blocking read during setup or transfer.
        if (!token.CanBeCanceled) return Console.ReadLine()?.Trim();
        return Task.Run(Console.ReadLine, token).WaitAsync(token).GetAwaiter().GetResult()?.Trim();
    }

    private static bool Confirm(string label, CancellationToken token) => Ask(label + " Введите да для согласия.", token)?.ToLowerInvariant() is "да" or "yes";

    private static string? SelectHost(CancellationToken token = default)
    {
        string? kind = Ask("1. Локальная сеть\n2. Через интернет · Cloudflare, тестовый доступ\n0. Отмена", token);
        if (kind == "2") return Internet;
        if (kind != "1") return null;
        Console.WriteLine("Выберите интерфейс или укажите IP:порт. Порт 0 назначается автоматически.");
        var choices = NetworkInterface.GetAllNetworkInterfaces()
            .Where(net => net.OperationalStatus == OperationalStatus.Up)
            .SelectMany(net => net.GetIPProperties().UnicastAddresses)
            .Select(entry => entry.Address).Where(PartyServer.IsLocalAddress)
            .Append(IPAddress.Loopback).Distinct().OrderBy(IPAddress.IsLoopback).ToArray();
        for (int i = 0; i < choices.Length; i++)
            Console.WriteLine($"{i + 1}. {choices[i]}" + (IPAddress.IsLoopback(choices[i]) ? " · только на этом компьютере" : ""));
        string? input = Ask("Номер интерфейса или IP:порт", token);
        return int.TryParse(input, out int n) ? n >= 1 && n <= choices.Length ? new IPEndPoint(choices[n - 1], 0).ToString() : null : input;
    }

    public static Task<int> FromMenu(bool create, int? seed, bool ascii, bool plain)
    {
        if (!create)
        {
            string? url = Ask("Вставьте HTTPS-адрес из приглашения или оставьте строку пустой для выхода.");
            if (string.IsNullOrEmpty(url)) return Task.FromResult(0);
            string? recovery = Ask("Для повторной доставки разрешения укажите файл получателя. Для обычной игры нажмите Enter.");
            return RunAsync(null, url, null, null, null, ascii, plain, string.IsNullOrEmpty(recovery) ? null : recovery);
        }
        if (SelectHost() is not { } address) return Task.FromResult(0);
        string? path = Ask("Отдельный файл отряда для создания или продолжения. Enter · party.v16.json");
        if (path == null) return Task.FromResult(0);
        if (path.Length == 0) path = "party.v16.json";
        int? players = null;
        if (!File.Exists(path))
        {
            if (!int.TryParse(Ask("Число героев от 2 до 4"), out int size) || size is < 2 or > 4)
                return Task.FromResult(Error("Нужны от 2 до 4 героев."));
            players = size;
        }
        else seed = null;
        return RunAsync(address, null, path, seed, players, ascii, plain);
    }

    public static async Task<int> RunAsync(string? host, string? guest, string? path, int? seed, int? players, bool ascii,
        bool plain = false, string? recovery = null)
    {
        using var stop = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            stop.Cancel();
        }
        Console.CancelKeyPress += Cancel;
        try
        {
            var terminal = new PartyTerminal(ascii, plain, stop.Token);
            if (host != null)
            {
                var store = new SaveStore(path!);
                using var session = store.OpenSession();
                var saved = store.ReadNetwork();
                if (saved?.Status == HostStatus.Waiting)
                    return Error("Ожидание передачи. Подключитесь к прежнему хосту с --adr АДРЕС --recover ФАЙЛ.");
                if (saved != null && (seed != null || players != null))
                    return Error("Поход уже существует. При продолжении уберите --players и --seed.");
                if (saved?.Status == HostStatus.Transferred)
                    Console.WriteLine("Только повторная доставка прежнему получателю. Игровые команды заблокированы.");
                else CheckPath(store);
                Console.WriteLine(Trust);
                var member = saved == null ? Choose(stop.Token) : null;
                if (saved == null && member == null) return Error("Проверьте имя и номер класса.");
                await using var server = await Open(host, stop.Token);
                if (server == null) return 0;
                return await Serve(terminal, server, store, member, seed, players, stop.Token);
            }
            if (!Uri.TryCreate(guest, UriKind.Absolute, out var uri) || !PartyClient.IsValidAddress(uri))
                return Error("Нужен HTTPS-адрес из приглашения без пути и параметров.");
            return await Guest(terminal, uri, recovery, stop.Token);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return 0; }
        catch (Exception error) when (error is InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            return Error("Проверьте адрес и отдельный файл отряда. Одиночный поход и записи для разбора не подходят.");
        }
        catch (Exception error) when (ConnectionError(error))
        {
            return Error(host != null
                ? "Не удалось открыть хост. Проверьте адрес, свободный порт, доступность файла и блокировку другим процессом."
                : "Не удалось подключиться. Сверьте адрес, отпечаток и доступность сервера. Для передачи проверьте состояние файла.");
        }
        finally { Console.CancelKeyPress -= Cancel; }
    }

    private static int Error(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }

    private static PartyMember? Choose(CancellationToken token)
    {
        var name = Ask("Имя героя", token);
        if (name == null || !Character.ValidName(name)) return null;
        var classes = Enum.GetValues<CharacterClassEnum>();
        for (int i = 0; i < classes.Length; i++)
            Console.WriteLine($"{i + 1}. {Labels.Class(classes[i])}");
        return int.TryParse(Ask("Номер класса", token), out int choice) && choice >= 1 && choice <= classes.Length
            ? new(name, classes[choice - 1]) : null;
    }

    private static void CheckPath(SaveStore store)
    {
        if (string.Equals(store.FilePath, Path.GetFullPath(SaveStore.DefaultPath), StringComparison.OrdinalIgnoreCase) ||
            Directory.Exists(store.FilePath)) throw new InvalidDataException("Выберите отдельный файл для отряда.");
        string directory = Path.GetDirectoryName(store.FilePath)!;
        Directory.CreateDirectory(directory);
        using var probe = new FileStream(Path.Combine(directory, Path.GetRandomFileName()), FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    private static async Task<PartyHost?> Open(string address, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            IPEndPoint? local = null;
            if (address != Internet)
            {
                if (!IPEndPoint.TryParse(address, out local) || !PartyServer.IsLocalAddress(local.Address))
                    throw new ArgumentException("Укажите локальный IP и порт.");
                Console.WriteLine($"Запуск на {local}. Для остановки введите q.");
            }
            else if (!QuickTunnel.Available)
                Console.WriteLine("В этой сборке нет cloudflared. Нужна однофайловая поставка с агентом.");
            else if (!Confirm(Privacy + " Запустить вложенный агент до выхода из игры?", token)) return null;

            if (local != null || QuickTunnel.Available)
            {
                try { return await PartyHost.Open(local, token); }
                catch (Exception error) when (ConnectionError(error) && !token.IsCancellationRequested)
                {
                    if (local != null)
                    {
                        Console.Error.WriteLine("Проверьте, что интерфейс доступен и порт свободен. Для автоматического выбора укажите порт 0.");
                        throw;
                    }
                    Console.WriteLine("Нет связи с туннелем или не прошла проверка WebSocket. Приглашение не выдано.");
                }
            }
            string? next = Ask("1. Повторить\n2. Выбрать сеть заново\n0. Выйти с сохранением", token);
            if (next == "1") continue;
            if (next != "2" || SelectHost(token) is not { } another) return null;
            address = another;
        }
    }

    private static async Task<int> Serve(PartyTerminal terminal, PartyHost server, SaveStore store,
        PartyMember? member, int? seed, int? players, CancellationToken token)
    {
        PartyHost? retry = null;
        try
        {
            while (await PlayHost(terminal, retry ?? server, store, member, seed, players, token))
            {
                await (retry ?? server).DisposeAsync();
                Console.WriteLine("Туннель закрылся. Принятые решения сохранены. Потребуется новое приглашение.");
                Console.WriteLine("1. Повторить через интернет\n2. Выбрать сеть заново\n0. Выйти");
                string? choice = await terminal.NextLine(token);
                string? address = choice switch { "1" => Internet, "2" => SelectHost(token), _ => null };
                if (address == null) break;
                if (store.ReadNetwork() != null)
                {
                    member = null;
                    seed = players = null;
                }
                retry = await Open(address, token);
                if (retry == null) break;
                terminal = terminal.ForHost();
            }
            return 0;
        }
        finally
        {
            if (retry != null) await retry.DisposeAsync();
        }
    }

    // True means that the tunnel ended before the host closed the game.
    private static async Task<bool> PlayHost(PartyTerminal terminal, PartyHost server, SaveStore store,
        PartyMember? member, int? seed, int? players, CancellationToken token)
    {
        var archive = new RunArchive(store);
        var room = new PartyRoom(member, players, seed, store.ReadNetwork, store.WriteNetwork, archive.Update);
        room.Updated += (connection, view) =>
        {
            if (connection == PartyRoom.Local) terminal.Update(view);
        };
        server.Start(room);
        string program = Path.GetFileName(Environment.ProcessPath) is "dotnet" or "dotnet.exe"
            ? "dotnet BossOfTheDungeons.dll"
            : OperatingSystem.IsWindows() ? @".\BossOfTheDungeons.exe" : "./BossOfTheDungeons";
        if (File.Exists(Path.Combine("BossOfTheDungeons", "BossOfTheDungeons.csproj")))
            program = "dotnet run --project BossOfTheDungeons -c Release --no-build --";
        terminal.Invitation = $"{program} --adr {server.Address}";
        Console.WriteLine($"Приглашение для гостя\n{terminal.Invitation}");
        if (server.Fingerprint.Length > 0)
            Console.WriteLine($"Передайте отпечаток другу отдельно\nSHA-256 {server.Fingerprint}");
        if (room.HostView().Transferred) Console.WriteLine("Получателю нужно добавить --recover ФАЙЛ его копии.");
        if (terminal.Interactive)
        {
            Console.WriteLine("Скопируйте приглашение. Enter · открыть отряд");
            var input = terminal.NextLine(token);
            if (server.Disconnected is { } ended && await Task.WhenAny(input, ended) == ended)
            {
                Console.WriteLine("Туннель закрылся. Нажмите Enter для выбора сети.");
                await input;
                return true;
            }
            if (await input is null or "q" or "Q") return false;
        }
        terminal.Update(room.HostView());
        using var shutdown = token.Register(terminal.Closed);
        var play = terminal.Play(request => Task.FromResult(room.Send(PartyRoom.Local, request)));
        if (server.Disconnected is { } lost && await Task.WhenAny(play, lost) == lost)
        {
            terminal.Closed();
            await play;
            return !token.IsCancellationRequested;
        }
        await play;
        return false;
    }
}

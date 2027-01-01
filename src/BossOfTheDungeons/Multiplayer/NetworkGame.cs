using System.Net;
using System.Net.NetworkInformation;
using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Rooms;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Presentation.Parties;
using BossOfTheDungeons.Presentation.Parties.Board;
using BossOfTheDungeons.Relay;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;

namespace BossOfTheDungeons.Cli.Multiplayer;

internal static partial class NetworkGame
{
    private const string Internet = "internet";
    private const string ArchiveWarning = "Не удалось обновить Хронику. Откройте этот файл и выберите «Хроника → Обновить из сохранения».";
    private const string RelayPrivacyNotice = "Оператор ретранслятора видит адреса игроков и объём трафика. Игра шифрует данные между хостом и гостями.";
    private const string HostSaveNotice = "Файл похода хранится у хоста. Без него продолжить игру нельзя. Новый хост получит имена героев, сид и историю решений отряда, включая покупки и награды.";
    private const string DefaultPartyFile = "party.sqlite";

    public static Task<int> Workshop(bool create, HallPack pack, int? seed, bool ascii, bool plain, bool still)
    {
        if (!create)
        {
            string? invitation = Ask("Вставьте HTTPS-адрес из приглашения.");
            return string.IsNullOrEmpty(invitation) ? Task.FromResult(0) :
                RunAsync(null, invitation, null, null, null, ascii, plain, still: still, pack: pack);
        }
        if (SelectHost() is not { } address) return Task.FromResult(0);
        if (!int.TryParse(Ask("Сколько героев в отряде? Введите число от 2 до 4."), out int size) || size is < 2 or > 4)
            return Task.FromResult(Error("В отряде может быть от 2 до 4 героев."));
        return RunAsync(address, null, null, seed, size, ascii, plain, still: still, pack: pack);
    }

    private static string? Ask(string label, CancellationToken token = default)
    {
        Console.WriteLine(label);
        // Prompts run outside the fullscreen terminal. Ctrl+C must also
        // interrupt a blocking read during setup or transfer.
        if (!token.CanBeCanceled) return Console.ReadLine()?.Trim();
        return Task.Run(Console.ReadLine, token).WaitAsync(token).GetAwaiter().GetResult()?.Trim();
    }

    private static bool Confirm(string label, CancellationToken token) => Ask(label + " Чтобы согласиться, введите «да».", token)?.ToLowerInvariant() is "да" or "yes";

    private static string? SelectHost(CancellationToken token = default)
    {
        string? kind = Ask("1. Локальная сеть\n2. Через интернет · ретранслятор\n0. Отмена", token);
        if (kind == "2") return Internet;
        if (kind != "1") return null;
        Console.WriteLine("Выберите адрес из списка или укажите IP:порт. Для автоматического выбора порта укажите 0.");
        var choices = NetworkInterface.GetAllNetworkInterfaces()
            .Where(net => net.OperationalStatus == OperationalStatus.Up)
            .SelectMany(net => net.GetIPProperties().UnicastAddresses)
            .Select(entry => entry.Address).Where(LanAddress.IsLocalAddress)
            .Append(IPAddress.Loopback).Distinct().OrderBy(IPAddress.IsLoopback).ToArray();
        for (int i = 0; i < choices.Length; i++)
            Console.WriteLine($"{i + 1}. {choices[i]}" + (IPAddress.IsLoopback(choices[i]) ? " · только на этом компьютере" : ""));
        string? input = Ask("Номер из списка или IP:порт", token);
        return int.TryParse(input, out int n) ? n >= 1 && n <= choices.Length ? new IPEndPoint(choices[n - 1], 0).ToString() : null : input;
    }

    public static Task<int> FromMenu(bool create, int? seed, bool ascii, bool plain, bool still = false)
    {
        if (!create)
        {
            string? url = Ask("Вставьте HTTPS-адрес из приглашения или оставьте строку пустой для выхода.");
            if (string.IsNullOrEmpty(url)) return Task.FromResult(0);
            string? recovery = Ask("Для обычной игры нажмите Enter. Если вы ждёте разрешения стать хостом, укажите файл полученной копии.");
            return RunAsync(null, url, null, null, null, ascii, plain, string.IsNullOrEmpty(recovery) ? null : recovery, still);
        }
        if (SelectHost() is not { } address) return Task.FromResult(0);
        string? path = Ask($"Укажите файл похода отряда или запись .botd для пробы. Enter · {DefaultPartyFile}");
        if (path == null) return Task.FromResult(0);
        if (path.Length == 0) path = DefaultPartyFile;
        if (path.EndsWith(".botd", StringComparison.OrdinalIgnoreCase))
        {
            var recording = BattleRecordingFile.Read(path);
            string? action = Ask(recording.PartyPracticePrompt);
            if (action == null) return Task.FromResult(0);
            if (action == "") action = "1";
            if (!int.TryParse(action, out int turn)) return Task.FromResult(Error("Введите номер действия."));
            return RunAsync(address, null, null, null, null, ascii, plain, still: still, practice: recording, turn: turn);
        }
        int? players = null;
        if (!Path.Exists(path))
        {
            if (!int.TryParse(Ask("Сколько героев в отряде? Введите число от 2 до 4."), out int size) || size is < 2 or > 4)
                return Task.FromResult(Error("В отряде может быть от 2 до 4 героев."));
            players = size;
        }
        else seed = null;
        return RunAsync(address, null, path, seed, players, ascii, plain, still: still);
    }

    public static async Task<int> RunAsync(string? host, string? guest, string? path, int? seed, int? players, bool ascii,
        bool plain = false, string? recovery = null, bool still = false, HallPack? pack = null,
        BattleRecording? practice = null, int turn = 1)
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
            var terminal = new PartyTerminal(ascii, plain, stop.Token, still);
            if (practice != null && host != null)
            {
                var room = new PartyRoom(practice, turn, new PartyBoard());
                await using var live = await OpenHostAsync(host, stop.Token);
                if (live == null) return 0;
                return await RunRoomAsync(terminal, live, room, null, stop.Token)
                    ? Error("Связь потеряна. Откройте запись и соберите отряд заново.") : 0;
            }
            if (pack != null)
            {
                Console.WriteLine($"Мастерская · {pack.Name} · {pack.Id} · схема {pack.Schema} · {pack.Checksum}");
                Console.WriteLine("Каждому игроку нужна копия набора. Когда хост выйдет, комната закроется и добыча пропадёт.");
                if (host != null)
                {
                    var leader = ChooseHero(stop.Token);
                    if (leader == null) return Error("Проверьте имя и номер класса.");
                    await using var live = await OpenHostAsync(host, stop.Token);
                    if (live == null) return 0;
                    var room = new PartyRoom(leader, players, seed, pack, new PartyBoard());
                    return await RunRoomAsync(terminal, live, room, null, stop.Token)
                        ? Error("Связь с ретранслятором потеряна. Соберите отряд заново.") : 0;
                }
            }
            if (host != null)
            {
                var store = new SaveStore(path!);
                using var session = store.OpenSession();
                var saved = store.ReadNetwork();
                if (saved?.Status == HostStatus.Waiting)
                    return Error("Копия пока не даёт права вести поход. Запросите разрешение у прежнего хоста с --adr АДРЕС --recover ФАЙЛ.");
                if (saved != null && (seed != null || players != null))
                    return Error("Поход уже начат. Чтобы продолжить, уберите --players и --seed.");
                if (saved?.Status == HostStatus.Transferred)
                    Console.WriteLine("Хост уже передан. Здесь можно только повторно отправить разрешение тому же игроку.");
                else CheckPartySavePath(store);
                Console.WriteLine(HostSaveNotice);
                var member = saved == null ? ChooseHero(stop.Token) : null;
                if (saved == null && member == null) return Error("Проверьте имя и номер класса.");
                await using var server = await OpenHostAsync(host, stop.Token);
                if (server == null) return 0;
                if (saved == null) Console.WriteLine("Игра сохранит поход, когда все подтвердят состав.");
                return await HostCampaignAsync(terminal, server, store, member, seed, players, stop.Token);
            }
            if (!Uri.TryCreate(guest, UriKind.Absolute, out var uri) || !PartyClient.IsValidAddress(uri))
                return Error("Вставьте полный HTTPS-адрес из приглашения без лишних параметров.");
            return await PlayAsGuestAsync(terminal, uri, recovery, stop.Token, pack);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return 0; }
        catch (InvalidDataException error) when (practice != null) { return Error(error.Message); }
        catch (Exception error) when (error is InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            if (practice != null) return Error("Проверьте адрес хоста. Укажите локальный IP и порт или internet.");
            return Error(pack != null ? "Проверьте адрес и отпечаток комнаты мастерской." :
                "Проверьте адрес и путь к файлу отряда. Для сетевой игры нужен отдельный файл SQLite.");
        }
        catch (Exception error) when (PartyClient.ConnectionError(error))
        {
            if (practice != null) return Error("Не удалось открыть пробу. Проверьте адрес и убедитесь, что порт свободен.");
            return Error(host != null
                ? "Не удалось открыть комнату. Сверьте адрес и убедитесь, что порт свободен, а файл похода закрыт в других программах."
                : "Не удалось подключиться. Сверьте адрес и отпечаток с хостом. Если вы принимаете хост, проверьте файл похода.");
        }
        finally { Console.CancelKeyPress -= Cancel; }
    }

    private static int Error(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }

    private static PartyMember? ChooseHero(CancellationToken token)
    {
        var name = Ask("Имя героя", token);
        if (name == null || !Character.ValidName(name)) return null;
        var classes = Enum.GetValues<CharacterClassEnum>();
        for (int i = 0; i < classes.Length; i++)
            Console.WriteLine($"{i + 1}. {Archetypes.For(classes[i]).Name}");
        return int.TryParse(Ask("Номер класса", token), out int choice) && choice >= 1 && choice <= classes.Length
            ? new(name, classes[choice - 1]) : null;
    }

    private static void CheckPartySavePath(SaveStore store)
    {
        string path = store.Location;
        if (string.Equals(path, Path.GetFullPath(SaveStore.DefaultPath), StringComparison.OrdinalIgnoreCase) ||
            Directory.Exists(path))
            throw new InvalidDataException("Выберите отдельный файл SQLite для отряда.");
        // ReadNetwork already checked existing saves. For a new party, probe the directory
        // without leaving an empty save if the host cancels before the first vote.
        if (File.Exists(path)) return;
        string directory = Path.GetDirectoryName(path)
            ?? throw new InvalidDataException("Неверный путь к файлу отряда.");
        Directory.CreateDirectory(directory);
        using var probe = new FileStream(Path.Combine(directory, Path.GetRandomFileName()), FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    private static async Task<PartyHost?> OpenHostAsync(string address, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (address != Internet)
            {
                if (!IPEndPoint.TryParse(address, out var local) || !LanAddress.IsLocalAddress(local.Address))
                    throw new ArgumentException("Укажите локальный IP и порт.");
                Console.WriteLine($"Запуск на {local}. Для остановки введите q.");
                try { return await PartyHost.Open(local, token); }
                catch (Exception error) when (PartyClient.ConnectionError(error) && !token.IsCancellationRequested)
                {
                    Console.Error.WriteLine("Проверьте, доступен ли адрес и свободен ли порт. Чтобы игра выбрала порт, укажите 0.");
                    throw;
                }
            }

            try
            {
                return await OpenRelayHostAsync(token);
            }
            catch (Exception error) when (!token.IsCancellationRequested && IsRelayFailure(error))
            {
                Console.WriteLine(RelayErrorMessage(error));
            }
            string? next = Ask("1. Повторить\n2. Выбрать сеть заново\n0. Выйти", token);
            if (next == "1") continue;
            if (next != "2" || SelectHost(token) is not { } another) return null;
            address = another;
        }
    }

    private static string RelayErrorMessage(Exception error) => error switch
    {
        InvalidDataException or UnauthorizedAccessException or ArgumentException =>
            "Проверьте адрес ретранслятора и доступ к host.key. В Linux задайте файлу права 600 или 400.",
        _ => "Не удалось проверить связь. Сверьте адрес ретранслятора, его отпечаток и ключ. Проверьте, доступны ли порт и WebSocket."
    };

    private static bool IsRelayFailure(Exception error) => PartyClient.ConnectionError(error) ||
        error is InvalidDataException or UnauthorizedAccessException or ArgumentException;

    private static RelayAddress OperatorAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && RelayAddress.TryParse(uri, false, out var relay)
            ? relay : throw new InvalidDataException("Проверьте адрес ретранслятора.");

    private static Task<PartyHost> ConnectRelayAsync(RelayAddress relay, string keyPath, CancellationToken token)
    {
        string hostKey;
        try { hostKey = RelayIdentity.ReadToken(keyPath); }
        catch (IOException error) { throw new InvalidDataException("Не удалось прочитать host.key. Проверьте путь и права доступа.", error); }
        Console.WriteLine("Проверяем связь с хостом через ретранслятор…");
        return PartyHost.OpenInternet(relay, hostKey, token);
    }

    internal static async Task<int> CheckRelay(string[] args)
    {
        if (args is not ["--check-relay", var address, "--key-file", var path] || path.StartsWith("--", StringComparison.Ordinal))
            return Error("Запуск: --check-relay АДРЕС_РЕТРАНСЛЯТОРА --key-file ПУТЬ");
        try
        {
            await using var probe = await ConnectRelayAsync(OperatorAddress(address), path, CancellationToken.None);
            Console.WriteLine("Комната создана. Обмен с игровым хостом работает в обе стороны.");
            return 0;
        }
        catch (Exception error) when (IsRelayFailure(error)) { return Error(RelayErrorMessage(error)); }
    }

    private static async Task<PartyHost?> OpenRelayHostAsync(CancellationToken token)
    {
        // Never pair a preset key with a manually entered address or use an
        // invitation as operator configuration. Validate before echoing.
        string? address = Environment.GetEnvironmentVariable("BOTD_RELAY_ADDRESS");
        string? keyPath = Environment.GetEnvironmentVariable("BOTD_RELAY_KEY_FILE");
        RelayAddress? relay = null;
        if (!string.IsNullOrEmpty(address) || !string.IsNullOrEmpty(keyPath))
        {
            if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(keyPath))
            {
                Console.WriteLine("Задайте BOTD_RELAY_ADDRESS и BOTD_RELAY_KEY_FILE вместе или уберите обе переменные.");
                throw new InvalidDataException();
            }
            relay = OperatorAddress(address);
            Console.WriteLine($"Ретранслятор {relay.Address}");
        }
        if (!Confirm(RelayPrivacyNotice + " Создать комнату?", token)) return null;
        if (relay == null)
        {
            address = Ask("Вставьте адрес ретранслятора от доверенного оператора. Enter · отмена", token);
            if (string.IsNullOrEmpty(address)) return null;
            relay = OperatorAddress(address);
            keyPath = Ask("Путь к файлу host.key для этого ретранслятора. Enter · отмена", token);
        }
        if (string.IsNullOrEmpty(keyPath)) return null;
        return await ConnectRelayAsync(relay, keyPath, token);
    }

    private static async Task<int> HostCampaignAsync(PartyTerminal terminal, PartyHost server, SaveStore store,
        PartyMember? member, int? seed, int? players, CancellationToken token)
    {
        PartyHost? retry = null;
        try
        {
            while (await ResumeOrStartPartyAsync(terminal, retry ?? server, store, member, seed, players, token))
            {
                await (retry ?? server).DisposeAsync();
                Console.WriteLine("Связь с ретранслятором потеряна. После подключения отправьте друзьям новое приглашение и новый отпечаток.");
                Console.WriteLine("1. Повторить через интернет\n2. Выбрать сеть заново\n0. Выйти");
                string? choice = await terminal.NextLine(token);
                string? address = choice switch { "1" => Internet, "2" => SelectHost(token), _ => null };
                if (address == null) break;
                if (store.ReadNetwork() != null)
                {
                    member = null;
                    seed = players = null;
                }
                retry = await OpenHostAsync(address, token);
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

    // True means that the relay connection ended before the host closed the game.
    private static async Task<bool> ResumeOrStartPartyAsync(PartyTerminal terminal, PartyHost server, SaveStore store,
        PartyMember? member, int? seed, int? players, CancellationToken token)
    {
        var archive = new RunArchive(store);
        var room = new PartyRoom(member, players, seed, store, NetworkJournalJson.Instance, new PartyBoard(), archive);
        return await RunRoomAsync(terminal, server, room, archive, token);
    }

    private static async Task<bool> RunRoomAsync(PartyTerminal terminal, PartyHost server, PartyRoom room,
        RunArchive? archive, CancellationToken token)
    {
        room.Updated += (connection, view) =>
        {
            if (connection != PartyRoom.Local) return;
            terminal.Update(archive?.Error == null ? view : view with { Lines = [ArchiveWarning, .. view.Lines] });
        };
        server.Start(room);
        string program = Path.GetFileName(Environment.ProcessPath) is "dotnet" or "dotnet.exe"
            ? "dotnet BossOfTheDungeons.dll"
            : OperatingSystem.IsWindows() ? @".\BossOfTheDungeons.exe" : "./BossOfTheDungeons";
        if (File.Exists(Path.Combine("src", "BossOfTheDungeons", "BossOfTheDungeons.csproj")))
            program = "dotnet run --project src/BossOfTheDungeons -c Release --no-build --";
        string option = room.HostView().Mod == null ? "" : " --mod ФАЙЛ";
        terminal.Invitation = $"{program}{option} --adr {server.Address}";
        Console.WriteLine($"Приглашение для гостя\n{terminal.Invitation}");
        if (server.Fingerprint.Length > 0)
            Console.WriteLine($"Передайте отпечаток другу отдельно\nSHA-256 {server.Fingerprint}");
        if (room.HostView().Transferred) Console.WriteLine("Получателю нужно добавить --recover ФАЙЛ, где ФАЙЛ — путь к его копии.");
        if (terminal.Interactive)
        {
            Console.WriteLine("Скопируйте приглашение. Enter · открыть отряд");
            var input = terminal.NextLine(token);
            if (server.Disconnected is { } ended && await Task.WhenAny(input, ended) == ended)
            {
                Console.WriteLine("Связь с ретранслятором потеряна. Нажмите Enter для выбора сети.");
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

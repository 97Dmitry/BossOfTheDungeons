using System.Net;
using System.Net.NetworkInformation;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Multiplayer;
using BossOfTheDungeons.Infrastructure.Multiplayer.Client;
using BossOfTheDungeons.Infrastructure.Persistence;
using BossOfTheDungeons.Relay;
using BossOfTheDungeons.Relay.Transport;

namespace BossOfTheDungeons.Desktop.Network;

internal sealed partial class NetworkSession
{
    private const string Internet = "internet";
    private const string RelayPrivacy = "Оператор ретранслятора видит адреса и объём трафика. Игроки обмениваются зашифрованными данными.";
    private const string HandoffPrivacy = "Поход хранится у хоста. При передаче хоста другой игрок получит имена, сид и всю историю решений, включая покупки и награды.";
    private const string RecoveryInstructions = "Выберите копию похода, полученную при передаче хоста. Прежний хост должен открыть исходное сохранение.";

    private async Task StartMenu(int? seed)
    {
        switch (await Pick("Сетевой поход",
            new("Создать или продолжить", "Для отряда нужен отдельный файл SQLite. " + HandoffPrivacy),
            new("Присоединиться", "Попросите приглашение у хоста. Отпечаток сверьте по другому каналу. " + HandoffPrivacy),
            new("Восстановить передачу", RecoveryInstructions),
            new("Переиграть бой отряда", "Откройте запись .botd и выберите действие. Друзьям достаточно приглашения. Проба не меняет поход.")))
        {
            case 0:
                await Host(await SelectAddress(), null, null, seed);
                break;
            case 1:
                await Guest(await Invitation(), null);
                break;
            case 2:
                await Guest(await Invitation(), await Ask("Копия похода", RecoveryInstructions));
                break;
            case 3:
                await HostPractice(null, await Ask("Запись отряда", "Укажите путь к файлу .botd."), null);
                break;
        }
    }

    private Task<string> Invitation() => Ask("Приглашение", "Вставьте HTTPS-адрес из приглашения друга с помощью Ctrl+V.",
        valid: s => Uri.TryCreate(s, UriKind.Absolute, out var address) && PartyClient.IsValidAddress(address),
        warning: "Вставьте HTTPS-адрес из приглашения без команды запуска.");

    private async Task<PartyMember> Member()
    {
        var name = await Ask("Имя героя", "Для продолжения укажите те же имя и класс, что и при первом входе.",
            valid: Character.ValidName, warning: "Укажите от 1 до 18 знаков. Подойдут буквы, цифры, пробел, дефис, апостроф и подчёркивание.");
        var classes = Enum.GetValues<CharacterClassEnum>();
        int selected = await Pick("Класс героя", [.. classes.Select(c =>
            new Choice(Archetypes.For(c).Name, Archetypes.For(c).Opening))]);
        return new(name, classes[selected]);
    }

    private async Task<string> SelectAddress()
    {
        var addresses = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(e => e.Address)
            .Where(a => !IPAddress.IsLoopback(a) && LanAddress.IsLocalAddress(a)).Distinct().Append(IPAddress.Loopback).ToArray();
        int picked = await Pick("Как открыть комнату?",
            [.. addresses.Select(a => new Choice(a.ToString(), IPAddress.IsLoopback(a)
                ? "Только на этом компьютере. Игра выберет свободный порт."
                : "Для игроков в общей локальной сети. Игра выберет свободный порт.")),
            new("Указать IP и порт", "Для игры в локальной сети. Укажите 0, чтобы игра сама выбрала свободный порт."),
            new("Через интернет", RelayPrivacy + " Нужны адрес оператора и файл host.key.")]);
        if (picked < addresses.Length) return new IPEndPoint(addresses[picked], 0).ToString();
        if (picked > addresses.Length) return Internet;
        return await Ask("Локальный IP и порт", "Например, 192.168.1.12:0", valid: s => Local(s) != null,
            warning: "Проверьте IP и порт своего компьютера в локальной сети.");
    }

    private static IPEndPoint? Local(string address) =>
        IPEndPoint.TryParse(address, out var local) && LanAddress.IsLocalAddress(local.Address) ? local : null;

    private static SaveStore PartyStore(string path)
    {
        var store = new SaveStore(path);
        if (string.Equals(store.Location, Path.GetFullPath(SaveStore.DefaultPath), StringComparison.OrdinalIgnoreCase) ||
            Directory.Exists(store.Location))
            throw new InvalidDataException();
        return store;
    }

    private async Task<PartyHost> Open(string address)
    {
        if (address != Internet)
        {
            var local = Local(address) ?? throw new InvalidDataException();
            Wait("Открываем комнату");
            return await PartyHost.Open(local, Token);
        }

        // Prompting for one missing value could send a saved key to a different relay.
        string? value = Environment.GetEnvironmentVariable("BOTD_RELAY_ADDRESS");
        string? key = Environment.GetEnvironmentVariable("BOTD_RELAY_KEY_FILE");
        if (string.IsNullOrEmpty(value) != string.IsNullOrEmpty(key))
        {
            await Inform("Задайте BOTD_RELAY_ADDRESS и BOTD_RELAY_KEY_FILE вместе или уберите обе переменные.");
            throw new CancelPage();
        }
        if (string.IsNullOrEmpty(value))
            value = await Ask("Адрес ретранслятора", "Укажите адрес ретранслятора, которому доверяете. Приглашение в комнату сюда не подходит.");
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !RelayAddress.TryParse(uri, false, out var relay))
            throw new InvalidDataException();
        if (string.IsNullOrEmpty(key))
            key = await Ask("Путь к host.key", "Укажите путь к ключу этого ретранслятора. В Linux задайте файлу права 600 или 400.");
        if (await Pick("Создать комнату?", new("Создать", $"{relay.Origin} · {RelayPrivacy}"), new("Отмена", HandoffPrivacy)) != 0)
            throw new CancelPage();
        Wait("Проверяем ретранслятор");
        return await PartyHost.OpenInternet(relay, RelayIdentity.ReadToken(key), Token);
    }
}

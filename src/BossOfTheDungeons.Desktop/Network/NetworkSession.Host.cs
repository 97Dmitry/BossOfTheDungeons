using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Rooms;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Multiplayer;
using BossOfTheDungeons.Infrastructure.Persistence;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;
using BossOfTheDungeons.Presentation.Parties.Board;

namespace BossOfTheDungeons.Desktop.Network;

internal sealed partial class NetworkSession
{
    private const string ArchiveWriteWarning = "Не удалось записать итог в Хронику. В Хронике выберите «Обновить из сохранения».";

    private async Task HostPractice(string? address, string path, int? turn)
    {
        PartyRoom room;
        try
        {
            var recording = BattleRecordingFile.Read(path);
            turn ??= int.Parse(await Ask("Номер действия", recording.PartyPracticePrompt, "1",
                s => int.TryParse(s, out int n) && n > 0 && n <= recording.PartyPracticeTurns,
                "Укажите действие из записи."));
            room = new PartyRoom(recording, turn.Value, new PartyBoard());
        }
        catch (InvalidDataException error)
        {
            await Inform(error.Message, "Проба отряда");
            return;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            await Inform("Проверьте путь к записи .botd и доступ к файлу.", "Проба отряда");
            return;
        }
        try
        {
            await using var server = await Open(address ?? await SelectAddress());
            await PlayRoom(server, room, null);
        }
        catch (Exception error) when (!Token.IsCancellationRequested && ConnectionError(error))
        {
            await Inform("Проверьте адрес комнаты и доступ к сети. Для локальной игры укажите IP и свободный порт.", "Проба отряда");
        }
    }

    private async Task HostWorkshop(string address, int? players, int? seed, HallPack pack)
    {
        players ??= 2 + await Pick("Размер отряда", [.. Enumerable.Range(2, 3)
            .Select(i => new Choice($"{i} героя", $"«{pack.Name}» · {pack.Id} · сид {seed ?? 37}. " +
                "Отправьте набор всем игрокам заранее. После закрытия комнаты продолжить поход нельзя."))]);
        var member = await Member();
        await using var server = await Open(address);
        await PlayRoom(server, new PartyRoom(member, players, seed, pack, new PartyBoard()), null);
    }

    private async Task Host(string address, string? path, int? players, int? seed)
    {
        bool interactive = path == null;
        path ??= await Ask("Файл отряда", HandoffPrivacy + " Чтобы продолжить, выберите сохранение отряда. Для нового похода укажите новое имя файла.", "party.sqlite");
        Wait("Проверяем поход");
        var store = PartyStore(path);
        using var session = store.OpenSession();
        var saved = store.ReadNetwork();
        if (saved?.Status == HostStatus.Waiting)
        {
            await Inform("Нет разрешения от прежнего хоста. Выберите «Восстановить передачу» и введите его приглашение.");
            return;
        }
        PartyMember? member = null;
        if (saved == null)
        {
            if (Path.Exists(store.Location)) throw new InvalidDataException();
            players ??= 2 + await Pick("Размер отряда", [.. Enumerable.Range(2, 3)
                .Select(i => new Choice($"{i} героя", "Подтвердите состав, когда все войдут в комнату."))]);
            member = await Member();
        }
        else if (interactive) seed = null;
        else if (players != null || seed != null)
        {
            await Inform("Состав и сид уже записаны. Для продолжения уберите --players и --seed.");
            return;
        }
        await using var server = await Open(address);
        await Serve(server, store, member, players, seed);
    }

    private async Task Serve(PartyHost server, SaveStore store, PartyMember? member = null,
        int? players = null, int? seed = null)
    {
        var archive = new RunArchive(store);
        var room = new PartyRoom(member, players, seed, store, NetworkJournalJson.Instance, new PartyBoard(), archive);
        await PlayRoom(server, room, archive);
    }

    private async Task PlayRoom(PartyHost server, PartyRoom room, RunArchive? archive)
    {
        var feed = new RoomFeed();
        room.Updated += (client, view) =>
        {
            if (client == PartyRoom.Local)
                feed.Publish(archive?.Error == null ? view : view with { Lines = [ArchiveWriteWarning, .. view.Lines] });
        };
        server.Start(room);
        feed.Publish(room.HostView());
        bool disconnected = await Play(feed, request => Task.FromResult(room.Send(PartyRoom.Local, request)),
            server: server);
        if (disconnected)
            await Inform(archive == null ? "Связь с ретранслятором потеряна. Для новой попытки снова соберите отряд." :
                "Связь с ретранслятором потеряна. Откройте комнату с тем же файлом. Отправьте новое приглашение и отдельно передайте отпечаток.");
    }
}

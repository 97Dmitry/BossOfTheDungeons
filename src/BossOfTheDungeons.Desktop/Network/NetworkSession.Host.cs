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
    private const string ArchiveWarning = "Не удалось обновить хронику. Попробуйте обновить её из сохранения.";

    private async Task HostWorkshop(string address, int? players, int? seed, HallPack pack)
    {
        players ??= 2 + await Pick("Размер отряда", [.. Enumerable.Range(2, 3)
            .Select(i => new Choice($"{i} героя", $"«{pack.Name}» · {pack.Id} · сид {seed ?? 37}. " +
                "Поделитесь набором заранее. Комната не сохраняется."))]);
        var member = await Member();
        await using var server = await Open(address);
        await PlayRoom(server, new PartyRoom(member, players, seed, pack, new PartyBoard()), null);
    }

    private async Task Host(string address, string? path, int? players, int? seed)
    {
        bool interactive = path == null;
        path ??= await Ask("Файл отряда", Trust + " Укажите существующий поход для продолжения или новое имя файла.", "party.sqlite");
        Wait("Проверяем поход");
        var store = PartyStore(path);
        using var session = store.OpenSession();
        var saved = store.ReadNetwork();
        if (saved?.Status == HostStatus.Waiting)
        {
            await Inform("Копия ждёт разрешения. Выберите «Восстановить передачу» с приглашением прежнего хоста.");
            return;
        }
        PartyMember? member = null;
        if (saved == null)
        {
            if (Path.Exists(store.Location)) throw new InvalidDataException();
            players ??= 2 + await Pick("Размер отряда", [.. Enumerable.Range(2, 3)
                .Select(i => new Choice($"{i} героя", "Состав сохранится после подтверждения всех участников."))]);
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
                feed.Publish(archive?.Error == null ? view : view with { Lines = [ArchiveWarning, .. view.Lines] });
        };
        server.Start(room);
        feed.Publish(room.HostView());
        bool disconnected = await Play(feed, request => Task.FromResult(room.Send(PartyRoom.Local, request)),
            server: server);
        if (disconnected)
            await Inform(_pack != null ? "Связь с ретранслятором потеряна. Для новой попытки снова соберите отряд." :
                "Связь с ретранслятором потеряна. Откройте комнату заново с тем же файлом и отправьте игрокам новое приглашение и отпечаток.");
    }
}

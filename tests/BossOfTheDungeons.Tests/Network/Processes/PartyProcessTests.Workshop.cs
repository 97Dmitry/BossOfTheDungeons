using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Network;
using BossOfTheDungeons.Infrastructure.Workshop;
using BossOfTheDungeons.Tests.Workshop;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    [Fact]
    public async Task DesktopHostRefusesChangedRewardBeforeAdmittingTerminalWithSamePack()
    {
        var folder = Directory.CreateTempSubdirectory("botd-workshop-");
        try
        {
            string path = Path.Combine(folder.FullName, "Каменный двор.json");
            ModFile.CreateExample(path);
            using var client = new GameClient(Launch.Parse(["--mod", path, "--host", "127.0.0.1:0", "--players", "2"])!);
            var desktop = new Window(Assert.IsType<NetworkSession>(client.Network));
            await desktop.Submit("Имя героя", "Ива");
            await desktop.Pick("Воин");
            var (url, pin) = await desktop.Invitation();
            var stamp = ModStamp.From(ModFile.Read(path));
            Assert.Equal(stamp, desktop.Room.Mod);

            var guestPath = Path.Combine(folder.FullName, "Гость.json");
            ModFile.CreateExample(guestPath);
            var editor = ModFile.Open(guestPath, 37);
            Assert.Null(editor.Editor!.SetReward(0, editor.Editor.Source.Rewards[0] with { Gold = 26 }));
            Assert.Null(editor.Save());
            using (var wrong = new Player("--adr", url, "--mod", guestPath))
            {
                await wrong.Write(pin);
                await wrong.Write("Лис");
                await wrong.Write("3");
                await wrong.WaitForExit(2);
            }
            Assert.Empty(desktop.Room.Choices);
            Assert.Null(editor.Editor.Undo());
            Assert.Null(editor.Save());
            Assert.Equal(stamp, ModStamp.From(ModFile.Read(guestPath)));
            using var guest = new Player("--mod", guestPath, "--adr", url);
            await guest.Write(pin);
            await guest.Write("Лис");
            await guest.Write("3");
            await guest.Until("Сверьте с хостом код");
            await desktop.Act("allow-");
            await desktop.Act("ready-");
            await guest.Until("Ива · Воин · готов");
            await guest.Pick("Подтвердить состав");
            await desktop.Until(s => s.Room?.Battle != null);
            Assert.Equal("Развилка", desktop.Room.HallTitle);
            await guest.Exit();
            Assert.Empty(folder.GetFiles("*.sqlite*"));
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task TerminalHostAndDesktopGuestCompleteTheSamePinnedRouteThroughRelay()
    {
        var folder = Directory.CreateTempSubdirectory("botd-workshop-relay-");
        try
        {
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config);
            string address = await RelayAddress(relay, config);
            string path = Path.Combine(folder.FullName, "Набор.json");
            ModFile.CreateExample(path);
            using var owner = new Player("--host", "internet", "--mod", path, "--seed", "37");
            await owner.Write("Ива");
            await owner.Write("1");
            await ChooseRelay(owner, address, config);
            var (url, pin) = await RoomInvitation(owner, address);
            var pack = ModFile.Read(ModFileTests.Example);
            using var desktop = new Window(new NetworkSession(guest: url, pack: pack));
            await desktop.Submit("Отпечаток SHA-256", pin);
            await desktop.Submit("Имя героя", "Лис");
            await desktop.Pick("Маг");
            await desktop.Until(s => s.Title == "Допуск в отряд" && s.Choices[0].Detail.Contains("Сверьте с хостом код"));
            await owner.Pick("Допустить");
            await owner.Pick("Подтвердить состав");
            await desktop.Until(s => s.Lines.Any(line => line.Contains("Ива") && line.Contains("готов")));
            await desktop.Act("ready-");
            await desktop.Until(s => s.Room?.Battle != null);
            File.WriteAllText(path, "{}");
            while (desktop.Room.Battle is { } battle)
            {
                Assert.Equal(ModStamp.From(pack), desktop.Room.Mod);
                Assert.Equal("Развилка", desktop.Room.HallTitle);
                Assert.Equal(EnemyKind.Guard, Assert.Single(battle.Enemies).Kind);
                int revision = desktop.Room.Revision;
                if (battle.ActiveSeat == 1) await desktop.Act("hit:basic:");
                else await owner.Pick("Удар → враг");
                await desktop.Until(s => s.Room?.Revision > revision);
            }
            Assert.NotNull(desktop.Room.FinalBattle);
            await owner.Pick("Каменоломня");
            await desktop.Until(s => s.Room?.Choices.Any(c => c.Id.StartsWith("yes-")) == true);
            long vote = desktop.Room.Sequence;
            await owner.Pick("Подтвердить предложение");
            await desktop.Until(s => s.Room?.Sequence > vote);
            await desktop.Act("yes-");
            await desktop.Until(s => s.Lines.Any(l => l.Contains("Маршрут пройден")));
            Assert.Contains(desktop.Room.Lines, l => l.Contains("+3 оск."));
            Assert.Empty(desktop.Room.Choices);
            await owner.Until("Маршрут пройден");
            await owner.Exit();
            Assert.Empty(folder.GetFiles("*.sqlite*"));
        }
        finally { folder.Delete(true); }
    }
}

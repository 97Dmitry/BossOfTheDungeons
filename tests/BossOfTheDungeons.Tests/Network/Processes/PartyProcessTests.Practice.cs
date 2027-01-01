using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Network;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    [Fact]
    public async Task TerminalHostAndDesktopGuestCanUndoJointProtectionThroughTheRelay()
    {
        var folder = Directory.CreateTempSubdirectory("botd-brace-");
        try
        {
            string path = Path.Combine(folder.FullName, "Две Тени.botd");
            File.Copy(BattleExamples.PathTo("brace"), path);
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config);
            string address = await RelayAddress(relay, config);
            using var owner = new Player("--host", "internet", "--practice", path);
            await ChooseRelay(owner, address, config);
            var (url, pin) = await RoomInvitation(owner, address);
            using var desktop = new Window(new NetworkSession(guest: url));
            await desktop.Submit("Отпечаток SHA-256", pin);
            await desktop.Submit("Имя героя", "Герой 2");
            await desktop.Pick("Тень");
            await desktop.Until(s => s.Title == "Допуск в отряд" && s.Choices[0].Detail.Contains("Сверьте с хостом код"));
            await owner.Pick("Допустить");
            await owner.Pick("Щит к щиту");
            await desktop.Until(s => s.Room?.Battle?.Brace?.Partner == 1);
            Assert.True(desktop.Room.IsPractice);
            await desktop.Act("yes");
            await desktop.Until(s => s.Room?.Revision == 1);
            Assert.All(desktop.Room.Battle!.Heroes, hero => Assert.Equal(6, hero.Mana));
            await owner.Pick("Предложить отменить действие");
            await desktop.Act("practice:agree");
            await desktop.Until(s => s.Room?.Generation == 2);
            Assert.Equal(0, desktop.Room.Battle!.ActiveSeat);
            Assert.All(desktop.Room.Battle.Heroes, hero => Assert.Equal(7, hero.Mana));
            await owner.Exit();
            Assert.Equal(File.ReadAllBytes(BattleExamples.PathTo("brace")), File.ReadAllBytes(path));
            Assert.Empty(folder.GetFiles("*.sqlite*"));
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task DesktopHostNeedsTheTerminalMagesConsentBeforeSpendingTheSpark()
    {
        var launch = Launch.Parse(["--host", "127.0.0.1:0", "--practice", BattleExamples.PathTo("spark"), "--turn", "7"]);
        Assert.False(launch!.Save);
        using var client = new GameClient(launch);
        var desktop = new Window(Assert.IsType<NetworkSession>(client.Network));
        var (url, pin) = await desktop.Invitation();
        using var warrior = new Player("--adr", url);
        await warrior.Write(pin);
        await warrior.Write("Герой 2");
        await warrior.Write("1");
        await desktop.Act("allow-");
        await warrior.Until("Пауза");
        using var mage = new Player("--adr", url);
        await mage.Write(pin);
        await mage.Write("Герой 3");
        await mage.Write("3");
        await desktop.Act("allow-");
        await desktop.Act("revive:2", preview: true);
        await desktop.Act("yes");
        await desktop.Until(s => s.Room?.Lines.Contains("Ждём ответа · 3") == true);
        Assert.Equal(0, desktop.Room.Battle!.Heroes[2].Life);
        await mage.Until("Ждём ответа · 3");
        await mage.Pick("Подтвердить");
        await desktop.Until(s => s.Room?.Revision == 1);
        Assert.Equal(14, desktop.Room.Battle!.Heroes[2].Life);
        Assert.Equal(2, desktop.Room.Battle.ActiveSeat);
        await mage.Until("Ход ·");
        await mage.Exit();
        await warrior.Exit();
    }
}

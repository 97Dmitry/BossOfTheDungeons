using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Network;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Interface;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void PausesForecastsAndLongMenusFitAndNeverWriteRemoteEscapes(int width, int height)
    {
        var view = new RoomView(Guid.NewGuid(), 2, 84, 121, 3,
            ["Пауза. Передача хоста", "Союзник\x1b[2J", new string('Я', 140), "Завершение проверки"],
            [.. Enumerable.Range(0, 101).Select(i => new MenuChoice($"a{i}", $"Умение {i}\u202e"))],
            Ticket: "private", LastRequest: Guid.NewGuid(), LastAppliedAt: 82);
        var page = PartyTerminal.PageFor(view, "Внимание\x1b", ["Урон 42\x1b"]);
        foreach (bool ascii in new[] { false, true })
        {
            var top = Layout.Render(page, 100, 0, width, height, false, ascii: ascii);
            Assert.Contains("Пауза", top.Text);
            Assert.Contains("Прогноз", top.Text);
            Assert.Contains("Умение 100", top.Text);
            Assert.Equal(top, Layout.Render(page, 100, 0, width, height, false, ascii: ascii));
            var bottom = Layout.Render(page, 100, top.MaxScroll, width, height, false, ascii: ascii);
            Assert.Contains("Ваш запрос", bottom.Text);
            foreach (var frame in new[] { top, bottom })
            {
                Assert.DoesNotContain("private", frame.Text);
                Assert.DoesNotContain('\x1b', frame.Text);
                Assert.DoesNotContain('\u202e', frame.Text);
                Assert.Equal(height, frame.Text.Split('\n').Length);
                Assert.All(frame.Text.Split('\n'), line => Assert.True(line.Length < width));
            }
        }
        var waiting = PartyTerminal.PageFor(view with { Choices = [] }, null, null);
        Assert.Contains("Ожидание", Layout.Render(waiting, 0, 0, width, height, false).Text);
    }

    [Theory]
    [InlineData("6", true)]
    [InlineData("7", false)]
    public void MainMenuReturnsTheNetworkRoleAndReleasesSoloFileBeforeConnection(string input, bool host)
    {
        var folder = Directory.CreateTempSubdirectory("botd-title-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "solo.json"));
            var game = new Game(new Menu(new ScriptedTerminal(input) { Width = 42, Height = 16 }), store, null);
            Assert.Equal(0, game.Run());
            Assert.Equal(host, game.NetworkHost);
            using var session = store.OpenSession();
            Assert.False(File.Exists(store.FilePath));
            Assert.DoesNotContain(TitleScreen.Start(null, null, false).Options,
                option => option.Label is "Создать игру" or "Подключиться");
        }
        finally { folder.Delete(true); }
    }
}

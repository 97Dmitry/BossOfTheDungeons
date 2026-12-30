using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Infrastructure.Persistence;
using Microsoft.Xna.Framework.Graphics;

namespace BossOfTheDungeons.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--help"] or ["-h"])
        {
            Console.WriteLine(Launch.Help);
            return 0;
        }
        if (Launch.Parse(args) is not { } launch)
        {
            Console.Error.WriteLine(Launch.Help);
            return 2;
        }

        try
        {
            var store = launch.Save ? new SaveStore(launch.Path ?? SaveStore.DefaultPath) : null;
            using var session = CampaignSession.Open(store);
            var journey = launch.Begin(session);
            using var window = new DungeonGame(journey, launch);
            window.Run();
            if (session.Flush()) return 0;
            Console.Error.WriteLine($"Не удалось записать поход. {session.SaveError}");
            return 1;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or NoSuitableGraphicsDeviceException or DllNotFoundException)
        {
            Console.Error.WriteLine($"Не удалось запустить игру или записать данные. {error.Message}");
            return 1;
        }
    }
}

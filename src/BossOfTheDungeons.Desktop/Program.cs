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
            using var client = new GameClient(launch);
            using var window = new DungeonGame(client, launch);
            window.Run();
            if (client.Flush()) return 0;
            Console.Error.WriteLine("Не удалось записать поход.");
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

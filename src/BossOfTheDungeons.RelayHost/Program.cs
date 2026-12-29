using System.Text;
using BossOfTheDungeons.Relay;

namespace BossOfTheDungeons.RelayHost;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
        if (args is ["--licenses"])
        {
            foreach (string resource in new[] { "Runtime.License", "Runtime.Notices" })
            {
                using var input = typeof(Program).Assembly.GetManifestResourceStream(resource);
                if (input == null) return 2;
                using var reader = new StreamReader(input);
                Console.WriteLine(await reader.ReadToEndAsync());
            }
            return 0;
        }
        return await RelayCommand.RunAsync(args);
    }
}

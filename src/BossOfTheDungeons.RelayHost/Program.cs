using System.Text;
using BossOfTheDungeons.Relay;

namespace BossOfTheDungeons.RelayHost;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
        if (args is ["--metrics", "--config", var directory] &&
            !string.IsNullOrWhiteSpace(directory) && !directory.StartsWith("--", StringComparison.Ordinal))
            return await RelayCommand.ReportAsync(directory, PrometheusReport.Write, Console.Out, Console.Error);
        if (args is ["--help"])
        {
            Console.WriteLine("""
                --relay IP:ПОРТ --public https://АДРЕС:ПОРТ --config КАТАЛОГ [--service]
                --status --config КАТАЛОГ [--json]
                --metrics --config КАТАЛОГ
                --licenses
                """);
            return 0;
        }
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

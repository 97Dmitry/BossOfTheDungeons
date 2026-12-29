using System.Security.Cryptography;
using System.Text;
using BossOfTheDungeons.Application.Watch;

namespace BossOfTheDungeons.ExpeditionHost.Operations;

internal static class AccountCommands
{
    internal static async Task<int> RunAsync(string[] args, IWatchAccounts accounts)
    {
        if (args is ["--revoke", var existing]) return await accounts.RevokeAsync(existing, default) ? 0 : 1;
        if (args is not ["--issue", var alias, "--key-file", var path]) return 2;
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        byte[] key = Encoding.ASCII.GetBytes(RandomNumberGenerator.GetHexString(64));
        bool issued = false;
        using (var output = new FileStream(path, options))
        {
            output.Write(key);
            output.Flush(flushToDisk: true);
        }
        try
        {
            issued = await accounts.RegisterAsync(alias, SHA256.HashData(key), default);
            if (!issued) Console.Error.WriteLine("Это имя уже занято.");
            return issued ? 0 : 1;
        }
        finally
        {
            if (!issued) File.Delete(path);
            CryptographicOperations.ZeroMemory(key);
        }
    }
}

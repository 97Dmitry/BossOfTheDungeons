using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using BossOfTheDungeons.Application.Watch;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BossOfTheDungeons.ExpeditionHost.Api;

internal sealed class WatchAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IWatchAccounts accounts)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string NameOfScheme = "WatchKey";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string header = Request.Headers.Authorization.ToString();
        if (header.Length == 0) return AuthenticateResult.NoResult();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) || header.Length != 71 ||
            !header[7..].All(char.IsAsciiHexDigit))
            return AuthenticateResult.Fail("Неверный формат ключа.");
        byte[] digest = SHA256.HashData(Encoding.ASCII.GetBytes(header[7..]));
        var alias = await accounts.AuthenticateAsync(digest, Context.RequestAborted);
        if (alias == null) return AuthenticateResult.Fail("Неизвестный ключ.");
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, alias)], NameOfScheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), NameOfScheme));
    }
}

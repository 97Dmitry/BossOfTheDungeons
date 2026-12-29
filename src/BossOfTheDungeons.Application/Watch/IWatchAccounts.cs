namespace BossOfTheDungeons.Application.Watch;

public interface IWatchAccounts
{
    Task<bool> RegisterAsync(string alias, byte[] keyHash, CancellationToken token);
    Task<bool> RevokeAsync(string alias, CancellationToken token);
    Task<string?> AuthenticateAsync(byte[] keyHash, CancellationToken token);
}

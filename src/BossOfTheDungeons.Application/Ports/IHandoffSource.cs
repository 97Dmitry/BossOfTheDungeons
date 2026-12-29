namespace BossOfTheDungeons.Application.Ports;

public interface IHandoffSource
{
    Task<byte[]> DownloadAsync(TransferStamp stamp, CancellationToken token);
    Task<TransferStamp?> ReadyAsync(TransferStamp stamp);
    Task<bool> AcknowledgeAsync(TransferStamp stamp);
}

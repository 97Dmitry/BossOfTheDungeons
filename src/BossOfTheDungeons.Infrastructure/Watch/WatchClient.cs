using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BossOfTheDungeons.Contracts.Watch;
using Polly;
using Polly.Retry;

namespace BossOfTheDungeons.Infrastructure.Watch;

public sealed class WatchClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string? _key;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        MaxDepth = 8
    };

    // Retry transport failures only. A POST carries the same attempt id and
    // body on every try. A 409, a denial or a quota is an authoritative reply.
    private static readonly ResiliencePipeline Pipeline = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            Delay = TimeSpan.FromMilliseconds(200),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(
                e => e.StatusCode == null || (int)e.StatusCode >= 500)
        }).Build();

    public WatchClient(Uri origin, string? key = null)
    {
        if (!origin.IsAbsoluteUri || origin.UserInfo.Length > 0 || origin.PathAndQuery != "/" ||
            origin.Fragment.Length > 0 || !(origin.Scheme == "https" || origin.Scheme == "http" && origin.IsLoopback))
            throw new ArgumentException("Укажите HTTPS-адрес сервера Дозора. HTTP доступен только на этом компьютере.");
        if (key != null && (key.Length != 64 || !key.All(char.IsAsciiHexDigit)))
            throw new ArgumentException("Неверный формат ключа Дозора. Проверьте файл, указанный в --key-file.");
        _key = key;
        _http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        })
        {
            BaseAddress = origin,
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 64 * 1024
        };
    }

    public Task<Assignment> TodayAsync(CancellationToken token) =>
        ReadAsync<Assignment>(WatchProtocol.Today, false, null, token);
    public Task<Profile> ProfileAsync(CancellationToken token) =>
        ReadAsync<Profile>(WatchProtocol.Profile, true, null, token);
    public Task<Leaderboard> LeadersAsync(DateOnly? day, CancellationToken token) =>
        ReadAsync<Leaderboard>(WatchProtocol.Leaders + (day is { } date
            ? FormattableString.Invariant($"?day={date:yyyy-MM-dd}") : ""), false, null, token);

    public async Task<Receipt> SubmitAsync(EntryRequest entry, CancellationToken token)
    {
        var receipt = await ReadAsync<Receipt>(WatchProtocol.Entries, true, entry, token);
        for (int i = 0; i < 10 && receipt.State == "Pending"; i++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(400), token);
            receipt = await ReadAsync<Receipt>($"{WatchProtocol.Entries}/{entry.Attempt:D}", true, null, token);
        }
        if (receipt.Attempt != entry.Attempt || receipt.Day != entry.Day ||
            receipt.State is not ("Pending" or "Verified" or "Rejected" or "Failed") ||
            (receipt.State == "Verified") != (receipt.Result != null))
            throw new InvalidDataException("Квитанция относится к другой заявке. Результат этой попытки не подтверждён.");
        return receipt;
    }

    private async Task<T> ReadAsync<T>(string path, bool authenticated, EntryRequest? body, CancellationToken token)
    {
        return await Pipeline.ExecuteAsync(async ct =>
        {
            using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, path);
            if (authenticated) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
                _key ?? throw new InvalidOperationException("Для этого действия нужен ключ."));
            if (body != null) request.Content = JsonContent.Create(body);
            using var reply = await _http.SendAsync(request, ct);
            if (reply.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new UnauthorizedAccessException("Сервер отклонил ключ Дозора. Проверьте файл ключа или обратитесь к оператору.");
            reply.EnsureSuccessStatusCode();
            return await reply.Content.ReadFromJsonAsync<T>(Json, ct)
                ?? throw new InvalidDataException("Сервер Дозора не вернул данные. Повторите запрос позже.");
        }, token);
    }

    public void Dispose() => _http.Dispose();
}

using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.Domain.Watch;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BossOfTheDungeons.ExpeditionHost.Api;

internal sealed class EntryValidator : AbstractValidator<EntryRequest>
{
    public EntryValidator()
    {
        RuleFor(e => e.Day).NotEmpty().WithMessage("Укажите дату Дозора.");
        RuleFor(e => e.Attempt).NotEmpty().WithMessage("Укажите идентификатор попытки.");
        RuleFor(e => e.Decisions).Must(bytes => bytes is { Length: > 0 and <= WatchProtocol.MaxPayload })
            .WithMessage("Пришлите непустой журнал решений размером до 128 КиБ.");
    }
}

public static class WatchApi
{
    public static void AddWatchApi(this IServiceCollection services)
    {
        // The API authenticates bearer keys and has no persistent browser sessions.
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddProblemDetails();
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            options.SerializerOptions.AllowDuplicateProperties = false;
            options.SerializerOptions.MaxDepth = 8;
        });
        services.AddSingleton<IValidator<EntryRequest>, EntryValidator>();
        services.AddAuthentication(WatchAuthentication.NameOfScheme)
            .AddScheme<AuthenticationSchemeOptions, WatchAuthentication>(WatchAuthentication.NameOfScheme, _ => { });
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!context.Request.Path.StartsWithSegments(WatchProtocol.Root))
                    return RateLimitPartition.GetNoLimiter("health");
                var ip = context.Connection.RemoteIpAddress?.ToString() ?? "local";
                return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 240,
                    Window = TimeSpan.FromMinutes(1)
                });
            });
        });
    }

    public static void MapWatchApi(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet(WatchProtocol.Profile, (ClaimsPrincipal user) => new Profile(user.Identity!.Name!))
            .RequireAuthorization().WithName("MyProfile");
        app.MapGet(WatchProtocol.Today, (WatchService service) =>
        {
            var day = service.Current;
            return new Assignment(day.Day, day.Seed, day.HeroClass.ToString(),
                day.Order.Select(r => r.ToString()).ToArray(), DailyWatch.Limit, DailyWatch.BossLife);
        }).WithName("Today");
        app.MapGet(WatchProtocol.Leaders, Leaders).Produces<Leaderboard>().WithName("DailyLeaders");
        app.MapPost(WatchProtocol.Entries, Submit).RequireAuthorization()
            .Produces<Receipt>(202).Produces<Receipt>().ProducesValidationProblem()
            .ProducesProblem(409).ProducesProblem(429).WithName("SubmitRun");
        app.MapGet(WatchProtocol.Entries + "/{attempt:guid}", Lookup).RequireAuthorization()
            .Produces<Receipt>().ProducesProblem(404).WithName("FindReceipt");
    }

    private static async Task<IResult> Leaders(DateOnly? day, int? limit, WatchService service, CancellationToken token)
    {
        if (limit is < 1 or > WatchProtocol.MaxRows || day > service.Today)
            return Results.Problem(statusCode: 400, title: $"Выберите дату не позднее сегодняшней по UTC и запросите от 1 до {WatchProtocol.MaxRows} строк.");
        var board = await service.LeadersAsync(day, limit ?? 10, token);
        return Results.Ok(new Leaderboard(board.Day, board.Participants, board.Damage, DailyWatch.BossLife,
            board.Leaders.Select(e => new Standing(e.Player, e.Points, e.Floors, e.Seals, e.Ticks, e.Damage)).ToArray()));
    }

    private static async Task<IResult> Submit(EntryRequest request, ClaimsPrincipal principal,
        IValidator<EntryRequest> validator, WatchService service, CancellationToken token)
    {
        var validation = validator.Validate(request);
        if (!validation.IsValid) return Results.ValidationProblem(validation.ToDictionary());
        var result = await service.SubmitAsync(new Submission(principal.Identity!.Name!, request.Attempt,
            request.Day, request.Decisions), token);
        return result.Outcome switch
        {
            Admission.Disabled => Results.Unauthorized(),
            Admission.Created => Results.Accepted($"{WatchProtocol.Entries}/{request.Attempt:D}", Map(result.Receipt!)),
            Admission.Duplicate => Results.Ok(Map(result.Receipt!)),
            Admission.Expired => Results.Problem(statusCode: 409, title: "Дозор уже завершён."),
            Admission.Full => Results.Problem(statusCode: 429, title: "Лимит заявок исчерпан. Повторите отправку позже."),
            _ => Results.Problem(statusCode: 409, title: "Эта попытка уже отправлена с другими решениями.")
        };
    }

    private static async Task<IResult> Lookup(Guid attempt, ClaimsPrincipal principal, WatchService service, CancellationToken token)
    {
        var receipt = await service.ReceiptAsync(principal.Identity!.Name!, attempt, token);
        return receipt == null ? Results.NotFound() : Results.Ok(Map(receipt));
    }

    private static Receipt Map(WatchReceipt receipt) => new(receipt.Attempt, receipt.Day, receipt.State.ToString(),
        receipt.Score is { } s ? new Score(s.Floors, s.Seals, s.Ticks, s.Points, s.Damage) : null);
}

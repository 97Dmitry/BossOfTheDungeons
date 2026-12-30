using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace BossOfTheDungeons.ExpeditionHost.Api;

internal static class WatchOpenApi
{
    internal static void AddWatchOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            const string scheme = WatchAuthentication.NameOfScheme;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Boss of the Dungeons · Дозор";
                document.AddComponent(scheme, new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    Description = "Личный ключ, выданный оператором Дозора"
                });
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
                    operation.Security = [new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(scheme, context.Document)] = []
                    }];
                return Task.CompletedTask;
            });
        });
    }
}

using System.Text.Json.Serialization;
using PlanForge.Api.Http;

namespace PlanForge.Api;

/// <summary>
/// Registers services that belong to the HTTP layer only.
/// </summary>
internal static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<BadHttpRequestExceptionHandler>();
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddOpenApi();
        services.AddHealthChecks();

        return services;
    }
}

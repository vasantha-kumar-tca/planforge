namespace ReqMapper.Api;

/// <summary>
/// Registers services that belong to the HTTP layer only.
/// </summary>
internal static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddOpenApi();
        services.AddHealthChecks();

        return services;
    }
}

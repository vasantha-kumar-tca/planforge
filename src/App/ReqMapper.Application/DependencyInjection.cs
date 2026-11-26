using Microsoft.Extensions.DependencyInjection;

namespace ReqMapper.Application;

/// <summary>
/// Registers the application layer: use cases and their validators.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}

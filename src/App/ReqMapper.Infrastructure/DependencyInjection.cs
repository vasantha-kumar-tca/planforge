using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Agents;

namespace ReqMapper.Infrastructure;

/// <summary>
/// Registers the infrastructure layer: persistence, the LLM provider, and the adapters
/// that connect the reusable agents library to this application.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddReqMapperAgents();

        return services;
    }
}

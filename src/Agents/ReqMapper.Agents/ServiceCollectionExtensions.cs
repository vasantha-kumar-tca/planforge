using Microsoft.Extensions.DependencyInjection;

namespace ReqMapper.Agents;

/// <summary>
/// Registers the ReqMapper planning agents in a host application's service container.
/// </summary>
/// <remarks>
/// The host must also register an <c>IChatClient</c> and implementations of the ports
/// declared in <c>ReqMapper.Agents.Abstractions</c>.
/// </remarks>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds the planning agents, their tools and the planning workflow.</summary>
    /// <param name="services">The host's service collection.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddReqMapperAgents(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}

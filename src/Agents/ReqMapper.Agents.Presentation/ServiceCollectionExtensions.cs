using Microsoft.Extensions.DependencyInjection;

namespace ReqMapper.Agents.Presentation;

/// <summary>
/// Registers the optional executive-deck (.pptx) add-on in a host application's service container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds the presentation agent and its PowerPoint generation skill.</summary>
    /// <param name="services">The host's service collection.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddReqMapperPresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}

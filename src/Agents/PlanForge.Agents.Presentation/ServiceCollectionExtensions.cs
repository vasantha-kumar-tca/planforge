using Microsoft.Extensions.DependencyInjection;
using PlanForge.Agents.Abstractions.Presentation;

namespace PlanForge.Agents.Presentation;

/// <summary>
/// Registers the optional deck (.pptx) add-on in a host application's service container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="IDeckGenerator"/> and what it needs. The host registers the Presentation agent's
    /// <c>IChatClient</c> under <see cref="Abstractions.AgentNames.Presentation"/> (or a default client); without one the deck uses fixed wording.
    /// </summary>
    /// <param name="services">The host's service collection.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>
    /// <see cref="IDeckGenerator"/> is added with <c>AddSingleton</c>, so it replaces a placeholder the host registered earlier.
    /// The host must also register logging (<c>AddLogging</c>).
    /// </remarks>
    public static IServiceCollection AddPlanForgePresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<PresentationChatClientResolver>();
        services.AddSingleton<IDeckGenerator, DeckGenerator>();

        return services;
    }
}

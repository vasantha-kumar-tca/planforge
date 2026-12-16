using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Agents.Abstractions;

namespace PlanForge.Agents.Presentation;

/// <summary>
/// Finds the <see cref="IChatClient"/> of the Presentation agent: the one the host registered under <see cref="AgentNames.Presentation"/>,
/// otherwise the host's unkeyed default, otherwise none. It asks for no catch-all key, so the host decides which agents have a model.
/// </summary>
/// <remarks>
/// This repeats the rule of the agents library's own resolver on purpose: that class is internal to the library, and this add-on
/// depends on the abstractions only.
/// </remarks>
internal sealed class PresentationChatClientResolver(IServiceProvider services)
{
    public IChatClient? Resolve() => services.GetKeyedService<IChatClient>(AgentNames.Presentation) ?? services.GetService<IChatClient>();
}

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace ReqMapper.Agents.Agents;

/// <summary>
/// Finds the <see cref="IChatClient"/> an agent should use: the one the host registered under the agent's
/// name, otherwise the host's unkeyed default, otherwise none (ADR 0023).
/// </summary>
/// <remarks>
/// This is the one place the library resolves a service by key. The key is data (the agent name) and an
/// unregistered client is an expected state, so it returns <see langword="null"/> instead of throwing.
/// It never asks for <see cref="KeyedService.AnyKey"/>: a host's catch-all registration must not be mistaken
/// for a client configured for this agent, because the host decides which agents have a model.
/// It resolves nothing but <see cref="IChatClient"/>.
/// </remarks>
internal sealed class AgentChatClientResolver(IServiceProvider services)
{
    public IChatClient? Resolve(string agentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentName);

        return services.GetKeyedService<IChatClient>(agentName) ?? services.GetService<IChatClient>();
    }
}

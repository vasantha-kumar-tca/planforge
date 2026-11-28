namespace ReqMapper.Agents.Abstractions;

/// <summary>
/// Facts about one agent that a host needs to validate its configuration for that agent.
/// </summary>
/// <remarks>
/// The library declares these facts; the host reads them from <see cref="AgentCatalog.All"/>
/// and never declares them itself. For example, a host rejects a model route for an agent with
/// <see cref="RequiresToolCalling"/> set when no endpoint in that route supports tool calling.
/// </remarks>
/// <param name="Name">The agent's name, one of the <see cref="AgentNames"/> constants.</param>
/// <param name="RequiresToolCalling">
/// <see langword="true"/> when the agent calls in-process function tools, so every model it is
/// routed to must support tool calling.
/// </param>
/// <param name="AcceptsExternalTools">
/// <see langword="true"/> when the host may grant the agent external tools (for example from an
/// MCP server). The library asks for external tools only for these agents.
/// </param>
public sealed record AgentDescriptor(string Name, bool RequiresToolCalling, bool AcceptsExternalTools);

using Microsoft.Extensions.AI;

namespace PlanForge.Infrastructure.Ai;

/// <summary>One step of a model chain: a client for one profile, with the capabilities the chain needs to know.</summary>
internal sealed record LlmChainEntry(string ProfileName, string EndpointName, string Model, bool ToolCalling, IChatClient Client);

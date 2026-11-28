using Microsoft.Extensions.AI;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>One step of a model chain: a client for one endpoint and model, with the capabilities the chain needs to know.</summary>
internal sealed record LlmChainEntry(string EndpointName, string Model, bool ToolCalling, IChatClient Client);

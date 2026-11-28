namespace ReqMapper.Infrastructure.Ai;

/// <summary>A model chain could not answer for a reason that is not an endpoint's own error. The message never contains a key or prompt.</summary>
internal sealed class LlmChainException(string message) : Exception(message)
{
    public static LlmChainException NoToolCallingEndpoint(string agentName) =>
        new($"The chain of '{agentName}' has no endpoint with ToolCalling: true, but the request uses tools. " +
            "Add such an endpoint to the chain in Llm:Default or Llm:Agents.");

    public static LlmChainException BlankContent(string agentName, string endpointName) =>
        new($"Endpoint '{endpointName}' kept returning blank content for '{agentName}' and no fallback answered.");
}

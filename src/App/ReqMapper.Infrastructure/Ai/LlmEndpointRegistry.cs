using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Turns an endpoint name and a model into an <see cref="IChatClient"/> (ADR 0010). Every endpoint is built the
/// same way: the OpenAI SDK with the endpoint's base URL and key, over the named <c>"Llm"</c> HttpClient.
/// </summary>
/// <remarks>
/// Per endpoint the pipeline is the SDK client wrapped by <see cref="StructuredOutputChatClient"/>, which adapts
/// the request to the endpoint's structured-output support. The SDK's retry policy retries transient HTTP failures
/// on the same endpoint; moving to the next endpoint is the job of <c>FallbackChatClient</c> alone.
/// OpenTelemetry and logging wrap the per-agent chain once, never an endpoint client.
/// </remarks>
internal sealed class LlmEndpointRegistry(IOptions<LlmOptions> options, IHttpClientFactory httpClientFactory)
{
    private const string NotValidatedMessage = "Llm options are validated at startup; this value cannot be missing.";

    /// <summary>The chain of a route: its primary entry, then each fallback, in order.</summary>
    public IReadOnlyList<LlmChainEntry> BuildChain(LlmRouteOptions route)
    {
        ArgumentNullException.ThrowIfNull(route);

        LlmResilienceOptions resilience = options.Value.Resilience;
        List<LlmChainEntry> chain = [CreateEntry(route.Endpoint, route.Model, resilience.MaxRetriesPerEndpoint, resilience.AttemptTimeout)];
        chain.AddRange(route.Fallbacks.Select(fallback =>
            CreateEntry(fallback.Endpoint, fallback.Model, resilience.MaxRetriesPerEndpoint, resilience.AttemptTimeout)));

        return chain;
    }

    /// <summary>
    /// A client for the startup probe: the endpoint's default model, no retries (the probe sends exactly one
    /// request) and the probe's own timeout.
    /// </summary>
    public IChatClient CreateProbeClient(string endpointName) =>
        CreateEntry(endpointName, model: null, maxRetries: 0, options.Value.StartupProbe.Timeout).Client;

    private LlmChainEntry CreateEntry(string? endpointName, string? model, int maxRetries, TimeSpan attemptTimeout)
    {
        string name = endpointName ?? throw new InvalidOperationException(NotValidatedMessage);
        LlmEndpointOptions endpoint = options.Value.Endpoints[name];
        string resolvedModel = model ?? endpoint.Model ?? throw new InvalidOperationException(NotValidatedMessage);

        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = endpoint.BaseUrl ?? throw new InvalidOperationException(NotValidatedMessage),
            RetryPolicy = new ClientRetryPolicy(maxRetries),
            NetworkTimeout = attemptTimeout,

            // The HttpClient never times out by itself (the "Llm" client sets an infinite timeout) so the
            // SDK's NetworkTimeout alone decides when one attempt is too slow.
            Transport = new HttpClientPipelineTransport(httpClientFactory.CreateClient(LlmServiceCollectionExtensions.HttpClientName)),
        };

        var client = new OpenAIClient(new ApiKeyCredential(endpoint.ApiKey ?? throw new InvalidOperationException(NotValidatedMessage)), clientOptions);

        IChatClient sdkClient = client.GetChatClient(resolvedModel).AsIChatClient();

        return new LlmChainEntry(name, resolvedModel, endpoint.ToolCalling, new StructuredOutputChatClient(sdkClient, endpoint.StructuredOutput));
    }
}

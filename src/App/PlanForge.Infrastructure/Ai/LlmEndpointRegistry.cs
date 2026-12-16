using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using PlanForge.Infrastructure.Ai.Middleware;
using PlanForge.Infrastructure.Ai.Options;

namespace PlanForge.Infrastructure.Ai;

/// <summary>
/// Turns a model profile (an endpoint plus a model) into an <see cref="IChatClient"/> (ADR 0010). Every profile is built the
/// same way: the OpenAI SDK with the endpoint's base URL and key, over the named <c>"Llm"</c> HttpClient.
/// </summary>
/// <remarks>
/// Per profile the pipeline is the SDK client wrapped by <see cref="StructuredOutputChatClient"/>, which adapts
/// the request to the profile's structured-output support. The SDK's retry policy retries transient HTTP failures
/// on the same endpoint; moving to the next profile is the job of <c>FallbackChatClient</c> alone.
/// OpenTelemetry and logging wrap the per-agent chain once, never a profile client.
/// </remarks>
internal sealed class LlmEndpointRegistry(IOptions<LlmOptions> options, IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
{
    private const string NotValidatedMessage = "Llm options are validated at startup; this value cannot be missing.";

    /// <summary>The chain of a route: its primary profile, then each fallback, in order.</summary>
    public IReadOnlyList<LlmChainEntry> BuildChain(LlmRouteOptions route)
    {
        ArgumentNullException.ThrowIfNull(route);

        LlmResilienceOptions resilience = options.Value.Resilience;

        return [.. LlmUsage.ProfilesOf(route).Select(profile => CreateEntry(profile, resilience.MaxRetriesPerEndpoint, resilience.AttemptTimeout))];
    }

    /// <summary>
    /// A client for the startup probe: the profile's model, no retries (the probe sends exactly one
    /// request) and the probe's own timeout.
    /// </summary>
    public IChatClient CreateProbeClient(string profileName) =>
        CreateEntry(profileName, maxRetries: 0, options.Value.StartupProbe.Timeout).Client;

    private LlmChainEntry CreateEntry(string profileName, int maxRetries, TimeSpan attemptTimeout)
    {
        LlmModelProfileOptions profile = options.Value.Models[profileName];
        string endpointName = profile.Endpoint ?? throw new InvalidOperationException(NotValidatedMessage);
        LlmEndpointOptions endpoint = options.Value.Endpoints[endpointName];
        string modelId = profile.ModelId ?? throw new InvalidOperationException(NotValidatedMessage);

        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = endpoint.BaseUrl ?? throw new InvalidOperationException(NotValidatedMessage),
            RetryPolicy = new LlmRetryPolicy(maxRetries, timeProvider),
            NetworkTimeout = attemptTimeout,

            // The HttpClient never times out by itself (the "Llm" client sets an infinite timeout) so the
            // SDK's NetworkTimeout alone decides when one attempt is too slow.
            Transport = new HttpClientPipelineTransport(httpClientFactory.CreateClient(LlmServiceCollectionExtensions.HttpClientName)),
        };

        var client = new OpenAIClient(new ApiKeyCredential(endpoint.ApiKey ?? throw new InvalidOperationException(NotValidatedMessage)), clientOptions);

        IChatClient sdkClient = client.GetChatClient(modelId).AsIChatClient();

        return new LlmChainEntry(profileName, endpointName, modelId, profile.ToolCalling, new StructuredOutputChatClient(sdkClient, profile.StructuredOutput));
    }
}

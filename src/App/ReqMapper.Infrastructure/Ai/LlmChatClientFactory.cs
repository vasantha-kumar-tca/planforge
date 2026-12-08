using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;
using ReqMapper.Infrastructure.Telemetry;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Builds the <see cref="IChatClient"/> of one route: a <see cref="FallbackChatClient"/> over the route's endpoint
/// clients, wrapped once by OpenTelemetry and logging so one agent call is one logical span and log entry.
/// </summary>
internal sealed class LlmChatClientFactory(
    LlmEndpointRegistry registry,
    IOptions<LlmOptions> options,
    ILoggerFactory loggerFactory)
{
    /// <summary>The name logged and traced for the chain every agent without its own route uses.</summary>
    public const string DefaultChainName = "Default";

    public IChatClient Create(string chainName, LlmRouteOptions route)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chainName);
        ArgumentNullException.ThrowIfNull(route);

        var fallback = new FallbackChatClient(
            chainName,
            registry.BuildChain(route),
            options.Value.Resilience.MaxRetriesPerEndpoint,
            loggerFactory.CreateLogger<FallbackChatClient>());

        return new ChatClientBuilder(fallback)
            .UseOpenTelemetry(
                loggerFactory,
                AppTelemetry.LlmSourceName,
                client => client.EnableSensitiveData = false)
            .UseLogging(loggerFactory)
            .Build();
    }
}

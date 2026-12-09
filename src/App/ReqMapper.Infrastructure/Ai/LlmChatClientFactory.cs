using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;
using ReqMapper.Infrastructure.Telemetry;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Builds the <see cref="IChatClient"/> of one route: a <see cref="FallbackChatClient"/> over the route's endpoint
/// clients, wrapped once by OpenTelemetry and logging so one agent call is one logical span and log entry. A
/// fixed-message error client sits inside the telemetry client so a provider message never reaches a span.
/// </summary>
internal sealed class LlmChatClientFactory(
    LlmEndpointRegistry registry,
    IOptions<LlmOptions> options,
    ILoggerFactory loggerFactory)
{
    /// <summary>The name of the route every agent without its own route uses, and the agent name of the unkeyed client.</summary>
    public const string DefaultChainName = "Default";

    public IChatClient Create(string routeName, string agentName, LlmRouteOptions route)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(routeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentName);
        ArgumentNullException.ThrowIfNull(route);

        var fallback = new FallbackChatClient(
            routeName,
            agentName,
            registry.BuildChain(route),
            options.Value.Resilience.MaxRetriesPerEndpoint,
            loggerFactory.CreateLogger<FallbackChatClient>());

        return new ChatClientBuilder(fallback)
            .UseOpenTelemetry(
                loggerFactory,
                AppTelemetry.LlmSourceName,
                client => client.EnableSensitiveData = false)
            .UseLogging(loggerFactory)
            .Use(inner => new FixedMessageErrorChatClient(inner, agentName))
            .Build();
    }
}

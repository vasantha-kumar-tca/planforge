using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>Registers the LLM provider: options, profile clients, the startup probe and its health check.</summary>
public static class LlmServiceCollectionExtensions
{
    /// <summary>The name of the <see cref="HttpClient"/> every profile client sends through, so a test can replace its handler.</summary>
    internal const string HttpClientName = "Llm";

    private const string HealthCheckName = "llm";

    /// <summary>
    /// Registers the LLM provider (ADR 0030). With no <c>ApiKey</c> on any endpoint the LLM is
    /// not configured: the app still starts, no <see cref="IChatClient"/> is registered and the status reports
    /// <c>NotConfigured</c>. The shape rules of <see cref="LlmOptionsValidator"/> apply whenever any <c>Llm</c> setting is present.
    /// </summary>
    /// <remarks>
    /// The configuration is read here, not only through options, because one keyed client is registered
    /// per <c>Llm:Agents</c> entry and the DI container needs the keys at registration time.
    /// </remarks>
    public static IServiceCollection AddReqMapperLlm(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<LlmOptions>()
            .BindConfiguration(LlmOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<LlmOptions>, LlmOptionsValidator>();

        // The probe takes the registry and the "Llm" HttpClient even when it has nothing to probe; neither
        // creates a client until a profile is asked for.
        services.AddHttpClient(HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<LlmEndpointRegistry>();

        services.AddSingleton<LlmEndpointProbeResults>();
        services.AddSingleton<ILlmEndpointStatusReader>(provider => provider.GetRequiredService<LlmEndpointProbeResults>());
        services.AddHealthChecks().AddCheck<LlmEndpointHealthCheck>(HealthCheckName);

        LlmOptions configured = configuration.GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();
        if (configured.IsConfigured)
        {
            services.AddProfileClients(configured);
        }

        // Registered last, so options validation (a hosted service of its own) fails startup before the probe runs.
        services.AddHostedService<LlmEndpointProbe>();

        return services;
    }

    private static void AddProfileClients(this IServiceCollection services, LlmOptions configured)
    {
        services.AddSingleton<LlmChatClientFactory>();

        services.AddSingleton<IChatClient>(provider => provider.GetRequiredService<LlmChatClientFactory>()
            .Create(LlmChatClientFactory.DefaultChainName, DefaultRoute(provider)));

        foreach (string agentName in configured.Agents.Keys)
        {
            services.AddKeyedSingleton<IChatClient>(agentName, (provider, _) => provider.GetRequiredService<LlmChatClientFactory>()
                .Create(agentName, provider.GetRequiredService<IOptions<LlmOptions>>().Value.Agents[agentName]));
        }
    }

    // The validator guarantees a default whenever anything is configured.
    private static LlmRouteOptions DefaultRoute(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<LlmOptions>>().Value.Default
        ?? throw new InvalidOperationException("Llm:Default is validated at startup; it cannot be missing here.");
}

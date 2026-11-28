using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.SkillAliases;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.Matching;
using ReqMapper.Agents.Prompts;

namespace ReqMapper.Agents;

/// <summary>
/// Registers the ReqMapper planning agents in a host application's service container.
/// </summary>
/// <remarks>
/// The host must also implement and register <c>ISkillNameNormaliser</c>; startup fails with a clear message
/// if it does not. It may register an <c>IChatClient</c> per agent (keyed by the agent name) and an unkeyed
/// default; an agent with neither reports that no model is configured instead of failing.
/// </remarks>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds the planning agents, their tools and the planning workflow.</summary>
    /// <param name="services">The host's service collection.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddReqMapperAgents(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        AddOptionsValidation(services);

        services.TryAddSingleton<ISkillHolderCounter, SkillHolderCounter>();

        services.TryAddSingleton<PromptLibrary>();
        services.TryAddSingleton<AgentStepRunner>();

        // Scoped: they depend on the host's normaliser and chat clients, whose lifetimes the host chooses.
        services.TryAddScoped<AgentChatClientResolver>();
        services.TryAddScoped<AliasProposalVerifier>();
        services.TryAddScoped<ISkillAliasSuggester>(provider => new SkillAliasSuggester(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<AliasProposalVerifier>(),
            provider.GetRequiredService<ISkillNameNormaliser>(),
            provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>(),
            provider.GetRequiredService<ILogger<SkillAliasSuggester>>()));

        return services;
    }

    private static void AddOptionsValidation(IServiceCollection services)
    {
        // ValidateOnStart appends a registration on every call, so it runs once to keep the method idempotent.
        if (services.Any(descriptor => descriptor.ImplementationType == typeof(ReqMapperAgentsOptionsValidator)))
        {
            return;
        }

        services.AddOptions<ReqMapperAgentsOptions>().ValidateOnStart();
        services.AddSingleton<IValidateOptions<ReqMapperAgentsOptions>, ReqMapperAgentsOptionsValidator>();
    }
}

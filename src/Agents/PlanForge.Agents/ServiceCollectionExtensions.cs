using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.BlueprintDiscussion;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Abstractions.SkillAliases;
using PlanForge.Agents.Abstractions.SwapSuggestions;
using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.BlueprintAdvisor;
using PlanForge.Agents.Agents.GapRiskReviewer;
using PlanForge.Agents.Agents.IntakeChecker;
using PlanForge.Agents.Agents.RequirementsAnalyst;
using PlanForge.Agents.Agents.ResourceMatcher;
using PlanForge.Agents.Agents.SkillAliasSuggester;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Agents.SwapSuggester;
using PlanForge.Agents.Agents.TaskDecomposer;
using PlanForge.Agents.Agents.WhatIfParser;
using PlanForge.Agents.Allocation;
using PlanForge.Agents.Analysis;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.ExternalTools;
using PlanForge.Agents.Matching;
using PlanForge.Agents.Prompts;
using PlanForge.Agents.Risk;
using PlanForge.Agents.Workflow;

namespace PlanForge.Agents;

/// <summary>
/// Registers the PlanForge planning agents in a host application's service container.
/// </summary>
/// <remarks>
/// The host must also implement and register <c>ISkillNameNormaliser</c>; startup fails with a clear message
/// if it does not. To run planning it also registers <c>IRequirementsDocumentSource</c>,
/// <c>IResourcePoolSource</c>, <c>ISkillAliasSource</c> and <c>IPlanningCheckpointStore</c> (scoped, one user per scope); they are resolved when <c>IPlanningWorkflow</c> is. It may register an <c>IChatClient</c> per agent (keyed by the agent name) and an unkeyed
/// default; an agent with neither reports that no model is configured instead of failing. It may register an <c>IExternalToolSource</c> (a singleton)
/// to give the Solution Architect and the Gap and Risk Reviewer tools from outside the process.
/// </remarks>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds the planning agents, their tools and the planning workflow.</summary>
    /// <param name="services">The host's service collection.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddPlanForgeAgents(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        AddOptionsValidation(services);

        services.TryAddSingleton<ISkillHolderCounter, SkillHolderCounter>();
        services.TryAddSingleton<IPlanAllocator, PlanAllocator>();
        services.TryAddSingleton<IPlanRiskAnalyzer, PlanRiskAnalyzer>();

        // Without a host registration no agent gets an external tool and nothing changes (ADR 0015).
        services.TryAddSingleton<IExternalToolSource, NoExternalToolSource>();
        services.TryAddSingleton<PromptLibrary>();
        services.TryAddSingleton<AgentStepRunner>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<QuoteVerifier>();
        services.TryAddSingleton<ChunkAnalysisVerifier>();
        services.TryAddSingleton<IntakeCheckerStep>();
        services.TryAddSingleton<RequirementsAnalystStep>();
        services.TryAddSingleton<SolutionArchitectStep>();
        services.TryAddSingleton<TaskDecomposerStep>();
        services.TryAddSingleton<AllocationSuggestionChecker>();
        services.TryAddSingleton<ResourceMatcherStep>();
        services.TryAddSingleton<GapRiskReviewerStep>();

        // Scoped: they depend on the host's normaliser and chat clients, whose lifetimes the host chooses.
        services.TryAddScoped<AgentChatClientResolver>();
        services.TryAddScoped<AliasProposalVerifier>();
        services.TryAddScoped<ISkillAliasSuggester>(provider => new SkillAliasSuggester(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<AliasProposalVerifier>(),
            provider.GetRequiredService<ISkillNameNormaliser>(),
            provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>(),
            provider.GetRequiredService<ILogger<SkillAliasSuggester>>()));

        services.TryAddScoped<IWhatIfParser>(provider => new WhatIfParser(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>(),
            provider.GetRequiredService<ILogger<WhatIfParser>>()));

        services.TryAddScoped<ISwapSuggester>(provider => new SwapSuggester(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<PoolSkillIndexFactory>(),
            provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>(),
            provider.GetRequiredService<ILogger<SwapSuggester>>()));

        services.TryAddScoped<IBlueprintAdvisor>(provider => new BlueprintAdvisor(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<PoolSkillIndexFactory>(),
            provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>(),
            provider.GetRequiredService<ILogger<BlueprintAdvisor>>()));

        services.TryAddScoped<IAllocationReviewer>(provider => new AllocationReviewer(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<ResourceMatcherStep>(),
            provider.GetRequiredService<AllocationSuggestionChecker>(),
            provider.GetRequiredService<ILogger<AllocationReviewer>>()));

        services.TryAddScoped<IRiskReviewer>(provider => new RiskReviewer(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<GapRiskReviewerStep>(),
            provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>(),
            provider.GetRequiredService<ILogger<RiskReviewer>>()));

        AddPlanningWorkflow(services);

        return services;
    }

    private static void AddPlanningWorkflow(IServiceCollection services)
    {
        // Scoped: the reducer needs the host's normaliser, and the workflow needs the host's document source, pool
        // source, alias source and checkpoint store, which belong to one user's scope.
        services.TryAddScoped<IntakeSampleReader>();
        services.TryAddScoped<EvidenceReducer>();
        services.TryAddScoped<PoolSkillIndexFactory>();
        services.TryAddScoped<PlanningWorkflowFactory>();
        services.TryAddScoped<IPlanningWorkflow, PlanningWorkflowFacade>();
    }

    private static void AddOptionsValidation(IServiceCollection services)
    {
        // ValidateOnStart appends a registration on every call, so it runs once to keep the method idempotent.
        if (services.Any(descriptor => descriptor.ImplementationType == typeof(PlanForgeAgentsOptionsValidator)))
        {
            return;
        }

        services.AddOptions<PlanForgeAgentsOptions>().ValidateOnStart();
        services.AddSingleton<IValidateOptions<PlanForgeAgentsOptions>, PlanForgeAgentsOptionsValidator>();
    }
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.BlueprintDiscussion;
using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Abstractions.SkillAliases;
using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.BlueprintAdvisor;
using ReqMapper.Agents.Agents.GapRiskReviewer;
using ReqMapper.Agents.Agents.IntakeChecker;
using ReqMapper.Agents.Agents.RequirementsAnalyst;
using ReqMapper.Agents.Agents.ResourceMatcher;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.Agents.SolutionArchitect;
using ReqMapper.Agents.Agents.SwapSuggester;
using ReqMapper.Agents.Agents.TaskDecomposer;
using ReqMapper.Agents.Agents.WhatIfParser;
using ReqMapper.Agents.Allocation;
using ReqMapper.Agents.Analysis;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.ExternalTools;
using ReqMapper.Agents.Matching;
using ReqMapper.Agents.Prompts;
using ReqMapper.Agents.Risk;
using ReqMapper.Agents.Workflow;

namespace ReqMapper.Agents;

/// <summary>
/// Registers the ReqMapper planning agents in a host application's service container.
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
    public static IServiceCollection AddReqMapperAgents(this IServiceCollection services)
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
            provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>(),
            provider.GetRequiredService<ILogger<SkillAliasSuggester>>()));

        services.TryAddScoped<IWhatIfParser>(provider => new WhatIfParser(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>(),
            provider.GetRequiredService<ILogger<WhatIfParser>>()));

        services.TryAddScoped<ISwapSuggester>(provider => new SwapSuggester(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<PoolSkillIndexFactory>(),
            provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>(),
            provider.GetRequiredService<ILogger<SwapSuggester>>()));

        services.TryAddScoped<IBlueprintAdvisor>(provider => new BlueprintAdvisor(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<AgentStepRunner>(),
            provider.GetRequiredService<PromptLibrary>(),
            provider.GetRequiredService<PoolSkillIndexFactory>(),
            provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>(),
            provider.GetRequiredService<ILogger<BlueprintAdvisor>>()));

        services.TryAddScoped<IAllocationReviewer>(provider => new AllocationReviewer(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<ResourceMatcherStep>(),
            provider.GetRequiredService<AllocationSuggestionChecker>(),
            provider.GetRequiredService<ILogger<AllocationReviewer>>()));

        services.TryAddScoped<IRiskReviewer>(provider => new RiskReviewer(
            provider.GetRequiredService<AgentChatClientResolver>(),
            provider.GetRequiredService<GapRiskReviewerStep>(),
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
        if (services.Any(descriptor => descriptor.ImplementationType == typeof(ReqMapperAgentsOptionsValidator)))
        {
            return;
        }

        services.AddOptions<ReqMapperAgentsOptions>().ValidateOnStart();
        services.AddSingleton<IValidateOptions<ReqMapperAgentsOptions>, ReqMapperAgentsOptionsValidator>();
    }
}

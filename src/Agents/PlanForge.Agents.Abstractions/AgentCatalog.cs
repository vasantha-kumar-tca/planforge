namespace PlanForge.Agents.Abstractions;

/// <summary>
/// The descriptors of every agent in this library, one per <see cref="AgentNames"/> constant.
/// </summary>
/// <remarks>
/// Hosts validate their per-agent configuration against this catalog: a configured agent name
/// that has no descriptor here is unknown, and a descriptor's capabilities decide which
/// endpoints and external tools the agent may be given.
/// </remarks>
public static class AgentCatalog
{
    /// <summary>
    /// Every agent's descriptor, in pipeline order. Names are unique.
    /// </summary>
    public static IReadOnlyList<AgentDescriptor> All { get; } =
    [
        new(AgentNames.IntakeChecker, RequiresToolCalling: false, AcceptsExternalTools: false),
        new(AgentNames.RequirementsAnalyst, RequiresToolCalling: false, AcceptsExternalTools: false),
        new(AgentNames.SolutionArchitect, RequiresToolCalling: true, AcceptsExternalTools: true),
        new(AgentNames.TaskDecomposer, RequiresToolCalling: true, AcceptsExternalTools: false),
        new(AgentNames.ResourceMatcher, RequiresToolCalling: true, AcceptsExternalTools: false),
        new(AgentNames.GapRiskReviewer, RequiresToolCalling: false, AcceptsExternalTools: true),
        new(AgentNames.SkillAliasSuggester, RequiresToolCalling: false, AcceptsExternalTools: false),
        new(AgentNames.WhatIfParser, RequiresToolCalling: false, AcceptsExternalTools: false),
        new(AgentNames.SwapSuggester, RequiresToolCalling: false, AcceptsExternalTools: false),
        new(AgentNames.BlueprintAdvisor, RequiresToolCalling: false, AcceptsExternalTools: false),
        new(AgentNames.Presentation, RequiresToolCalling: false, AcceptsExternalTools: false),
    ];
}

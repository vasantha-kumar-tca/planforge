namespace ReqMapper.Agents.Abstractions;

/// <summary>
/// The stable names of the agents in this library.
/// </summary>
/// <remarks>
/// A name is the agent's identity everywhere: the key of the keyed <c>IChatClient</c> the host
/// registers for it, the configuration key under which the host routes it to a model
/// (for example <c>Llm:Agents:RequirementsAnalyst</c>), and the agent and executor ID stored in
/// workflow checkpoints. Renaming a constant breaks host configuration and stops existing
/// checkpoints from resuming, so the values never change once released.
/// Every name has exactly one <see cref="AgentDescriptor"/> in <see cref="AgentCatalog.All"/>.
/// </remarks>
public static class AgentNames
{
    /// <summary>Judges whether the documents describe something to build, before any analysis.</summary>
    public const string IntakeChecker = "IntakeChecker";

    /// <summary>Reads the requirements document and extracts the requirements and mandated technology.</summary>
    public const string RequirementsAnalyst = "RequirementsAnalyst";

    /// <summary>Proposes the technology stack: mandated technology first, then the team's skills.</summary>
    public const string SolutionArchitect = "SolutionArchitect";

    /// <summary>Breaks the approved blueprint into technical tasks with estimates.</summary>
    public const string TaskDecomposer = "TaskDecomposer";

    /// <summary>Explains the allocation that C# computed and suggests pins; it never assigns work itself.</summary>
    public const string ResourceMatcher = "ResourceMatcher";

    /// <summary>Reviews skill gaps and delivery risks and recommends hiring or upskilling.</summary>
    public const string GapRiskReviewer = "GapRiskReviewer";

    /// <summary>Suggests aliases that map differently written skill names to the same skill.</summary>
    public const string SkillAliasSuggester = "SkillAliasSuggester";

    /// <summary>Turns a plain-language what-if question into a structured plan change.</summary>
    public const string WhatIfParser = "WhatIfParser";

    /// <summary>Proposes alternative technologies for one blueprint layer in a short chat while the user swaps a choice.</summary>
    public const string SwapSuggester = "SwapSuggester";

    /// <summary>Discusses a proposed blueprint with the reviewer: answers why a choice was made and proposes changes.</summary>
    public const string BlueprintAdvisor = "BlueprintAdvisor";

    /// <summary>Writes the text of the optional presentation deck from an approved plan.</summary>
    public const string Presentation = "Presentation";
}

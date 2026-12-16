namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>How the Solution Architect treats the resource pool when it proposes a blueprint.</summary>
public enum BlueprintStrategy
{
    /// <summary>Prefer technologies the pool holds skills for when the documents leave a layer open.</summary>
    PreferPoolSkills,

    /// <summary>Choose the best technical fit and ignore the pool's skills. No choice is tagged pool-aligned.</summary>
    BestTechnicalFit,
}

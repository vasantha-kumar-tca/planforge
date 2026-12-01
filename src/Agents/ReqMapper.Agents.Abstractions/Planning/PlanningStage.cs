namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The step of the planning workflow a run is in.</summary>
public enum PlanningStage
{
    /// <summary>Reading the documents and collecting what they ask for.</summary>
    Analysing,

    /// <summary>The Solution Architect proposes the technology blueprint and C# checks it.</summary>
    DesigningBlueprint,

    /// <summary>The decision of the user is being applied to the blueprint.</summary>
    ApplyingDecision,
}

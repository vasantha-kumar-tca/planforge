namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The step of the planning workflow a run is in.</summary>
public enum PlanningStage
{
    /// <summary>The Intake Checker judges whether the documents describe something to build, and C# decides on its verdict.</summary>
    CheckingScope,

    /// <summary>Reading the documents and collecting what they ask for.</summary>
    Analysing,

    /// <summary>The Solution Architect proposes the technology blueprint and C# checks it.</summary>
    DesigningBlueprint,

    /// <summary>The decision of the user is being applied to the blueprint.</summary>
    ApplyingDecision,

    /// <summary>The Task Decomposer breaks the approved blueprint into technical tasks and C# checks them.</summary>
    DecomposingTasks,

    /// <summary>C# assigns the tasks to members within their capacity.</summary>
    AllocatingCapacity,
}

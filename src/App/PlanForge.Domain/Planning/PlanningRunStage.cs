namespace PlanForge.Domain.Planning;

/// <summary>The step of the planning workflow a run is in. More stages are added as the workflow grows.</summary>
public enum PlanningRunStage
{
    /// <summary>The Intake Checker decides whether the documents describe something to build.</summary>
    CheckingScope,

    /// <summary>The Requirements Analyst reads the documents.</summary>
    Analysing,

    /// <summary>The Solution Architect proposes the technology blueprint and C# checks it.</summary>
    DesigningBlueprint,

    /// <summary>The decision of the user is being applied to the blueprint.</summary>
    ApplyingDecision,

    /// <summary>The Task Decomposer breaks the approved blueprint into technical tasks and C# checks them.</summary>
    DecomposingTasks,

    /// <summary>C# assigns the tasks to the resource pool within its capacity.</summary>
    AllocatingCapacity,

    /// <summary>The Gap and Risk Reviewer explains the risks C# found in the allocated plan.</summary>
    ReviewingRisks,
}

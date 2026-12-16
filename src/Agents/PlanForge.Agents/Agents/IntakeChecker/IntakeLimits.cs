namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>The bounds C# puts on what the Intake Checker's verdict may show to a user.</summary>
internal static class IntakeLimits
{
    /// <summary>The fewest questions a clarification has.</summary>
    public const int MinQuestions = 2;

    /// <summary>The most questions a clarification has.</summary>
    public const int MaxQuestions = 5;

    /// <summary>The longest question kept. A longer one is dropped.</summary>
    public const int MaxQuestionCharacters = 300;

    /// <summary>The longest summary kept. A longer one is cut.</summary>
    public const int MaxSummaryCharacters = 400;

    /// <summary>The longest product name kept from the model. A longer one is cut.</summary>
    public const int MaxProductNameCharacters = 60;

    /// <summary>The longest conflict description kept from the model. A longer one is cut.</summary>
    public const int MaxConflictDescriptionCharacters = 200;

    /// <summary>The longest file name shown in a text. A longer one is cut to this length, ending in an ellipsis.</summary>
    public const int MaxFileNameCharacters = 60;

    /// <summary>The most conflicts kept; one question each.</summary>
    public const int MaxConflicts = MaxQuestions;
}

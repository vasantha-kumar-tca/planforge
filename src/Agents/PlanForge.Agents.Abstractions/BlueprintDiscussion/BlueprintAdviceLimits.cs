namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>The bounds the library applies to a model's advice; a host applies the same bounds to the turns it replays.</summary>
public static class BlueprintAdviceLimits
{
    /// <summary>The most changes one turn returns.</summary>
    public const int MaxChanges = 3;

    /// <summary>The longest technology or skill name, in characters; equals the blueprint's limit on a choice's text.</summary>
    public const int MaxNameLength = 100;

    /// <summary>The longest reason of a change, in characters.</summary>
    public const int MaxReasonLength = 300;

    /// <summary>The longest answer, in characters.</summary>
    public const int MaxAnswerLength = 1500;
}

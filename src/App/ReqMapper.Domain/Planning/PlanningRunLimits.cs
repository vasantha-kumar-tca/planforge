namespace ReqMapper.Domain.Planning;

/// <summary>The sizes the planning records can hold. Database column lengths follow these numbers.</summary>
public static class PlanningRunLimits
{
    public const int MaxFailureCodeLength = 100;

    public const int MaxFailureMessageLength = 1000;

    public const int MaxCheckpointIdLength = 200;

    /// <summary>The longest summary of what a document asks for, shown when planning needs more detail.</summary>
    public const int MaxClarificationSummaryLength = 400;

    public const int MinClarificationQuestions = 2;

    public const int MaxClarificationQuestions = 5;

    public const int MaxClarificationQuestionLength = 300;

    /// <summary>The longest technology or skill name a user may enter when swapping a blueprint choice.</summary>
    public const int MaxSwapTextLength = 100;

    /// <summary>The most decimal places of a task estimate, in hours.</summary>
    public const int MaxEstimateDecimalPlaces = 2;
}

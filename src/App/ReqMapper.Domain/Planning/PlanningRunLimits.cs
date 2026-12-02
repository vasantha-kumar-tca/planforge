namespace ReqMapper.Domain.Planning;

/// <summary>The sizes the planning records can hold. Database column lengths follow these numbers.</summary>
public static class PlanningRunLimits
{
    public const int MaxFailureCodeLength = 100;

    public const int MaxFailureMessageLength = 1000;

    public const int MaxCheckpointIdLength = 200;

    /// <summary>The longest technology or skill name a user may enter when swapping a blueprint choice.</summary>
    public const int MaxSwapTextLength = 100;

    /// <summary>The most decimal places of a task estimate, in hours.</summary>
    public const int MaxEstimateDecimalPlaces = 2;
}

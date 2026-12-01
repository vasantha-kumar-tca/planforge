namespace ReqMapper.Domain.Planning;

/// <summary>The sizes the planning records can hold. Database column lengths follow these numbers.</summary>
public static class PlanningRunLimits
{
    public const int MaxFailureCodeLength = 100;

    public const int MaxFailureMessageLength = 1000;

    public const int MaxCheckpointIdLength = 200;
}

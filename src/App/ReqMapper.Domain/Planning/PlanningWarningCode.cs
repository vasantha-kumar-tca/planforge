namespace ReqMapper.Domain.Planning;

/// <summary>What limited a step of a run that still finished.</summary>
public enum PlanningWarningCode
{
    /// <summary>The external documentation tools could not be reached, so the step ran without them.</summary>
    ExternalToolsUnavailable,
}

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Why a planning step carries a warning. The run goes on.</summary>
public enum WarningCode
{
    /// <summary>A configured external tool source could not be reached or failed, so the agent worked without it.</summary>
    ExternalToolsUnavailable,
}

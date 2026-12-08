namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>
/// One call an agent makes to an external tool, as shown live in the run panel. It is never stored. A call reports
/// <c>Running</c> and then <c>Done</c>, <c>Failed</c> or <c>TimedOut</c>, or only <c>Refused</c>; the client replaces the
/// line with the same agent and call number. It holds no tool result, no full argument and no key.
/// </summary>
/// <param name="RunId">The run the call belongs to.</param>
/// <param name="Stage">The planning stage that is working.</param>
/// <param name="AgentName">The agent that made the call.</param>
/// <param name="AgentDisplayName">The agent's name for people, for example "Solution Architect".</param>
/// <param name="SourceName">The external source, for example MicrosoftLearn.</param>
/// <param name="SourceDisplayName">The source's name for people, for example "Microsoft Learn".</param>
/// <param name="ToolName">The tool the agent called.</param>
/// <param name="ToolKind">Whether the tool searches, fetches a page, or is something else.</param>
/// <param name="CallNumber">The position of the call within the agent's step, from 1.</param>
/// <param name="Status">Running, Done, Refused, Failed or TimedOut.</param>
/// <param name="Refusal">Why a refused call was refused, or null.</param>
/// <param name="Target">A short, cleaned search phrase or page path, or null. At most 80 characters.</param>
public sealed record ExternalCallResponse(
    Guid RunId,
    string Stage,
    string AgentName,
    string AgentDisplayName,
    string SourceName,
    string SourceDisplayName,
    string ToolName,
    ExternalToolKind ToolKind,
    int CallNumber,
    string Status,
    string? Refusal,
    string? Target);

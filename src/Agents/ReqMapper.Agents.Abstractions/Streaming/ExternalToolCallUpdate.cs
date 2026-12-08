namespace ReqMapper.Agents.Abstractions.Streaming;

/// <summary>
/// The state of one external tool call, for display. It never holds a tool result, a full argument, a header or key, or a URL
/// query: <paramref name="Target"/> is built by the library from the arguments and capped in length.
/// </summary>
/// <param name="AgentName">The agent that made the call, a constant of <c>AgentNames</c>.</param>
/// <param name="SourceName">The external source the tool belongs to.</param>
/// <param name="ToolName">The tool's own name, without the source prefix.</param>
/// <param name="CallNumber">The position of the call within the agent's stage, from 1; unique for the agent across repair rounds. A call keeps its number from <see cref="ExternalCallStatus.Running"/> to its end.</param>
/// <param name="Status">Where the call is.</param>
/// <param name="Refusal">Why the call was refused; set only when <paramref name="Status"/> is <see cref="ExternalCallStatus.Refused"/>.</param>
/// <param name="Target">What the call is about: a search phrase, or the host and path of a page. <see langword="null"/> when none can be shown safely.</param>
public sealed record ExternalToolCallUpdate(
    string AgentName,
    string SourceName,
    string ToolName,
    int CallNumber,
    ExternalCallStatus Status,
    ExternalCallRefusal? Refusal,
    string? Target);

/// <summary>Where an external tool call is.</summary>
public enum ExternalCallStatus
{
    /// <summary>The call passed the checks and is waiting for the server.</summary>
    Running,

    /// <summary>The server answered.</summary>
    Done,

    /// <summary>The guard refused the call; the server was not called.</summary>
    Refused,

    /// <summary>The transport broke or the server answered with an error.</summary>
    Failed,

    /// <summary>The server did not answer in time.</summary>
    TimedOut,
}

/// <summary>Why the guard refused an external tool call.</summary>
public enum ExternalCallRefusal
{
    /// <summary>A URL argument is not https, or not on an allowed host.</summary>
    UrlNotAllowed,

    /// <summary>The step has used up its external call budget.</summary>
    BudgetUsedUp,

    /// <summary>The arguments are longer than the limit.</summary>
    ArgumentTooLong,

    /// <summary>An argument contains a hidden or line-break character.</summary>
    HiddenCharacter,

    /// <summary>An argument has a type the guard cannot check.</summary>
    UnsupportedArgument,
}

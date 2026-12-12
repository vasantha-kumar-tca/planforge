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

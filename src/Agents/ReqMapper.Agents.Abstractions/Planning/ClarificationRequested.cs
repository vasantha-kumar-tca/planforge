namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>
/// The documents do not describe something to build, so the run stops before analysis. It is the last update of the
/// stream: there is no blueprint, no task and no assignment.
/// </summary>
/// <param name="Summary">What the documents seem to ask for instead, at most 400 characters. Derived from untrusted text; show it as plain text.</param>
/// <param name="Questions">Two to five questions on what the documents are missing. Derived from untrusted text; show them as plain text.</param>
public sealed record ClarificationRequested(string Summary, IReadOnlyList<string> Questions) : PlanningUpdate;

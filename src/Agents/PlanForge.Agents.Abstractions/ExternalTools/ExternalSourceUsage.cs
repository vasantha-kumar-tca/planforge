namespace PlanForge.Agents.Abstractions.ExternalTools;

/// <summary>The calls one agent made to one external source.</summary>
/// <param name="SourceName">The source's name.</param>
/// <param name="Calls">Every call the guard saw, refused ones included.</param>
/// <param name="Refused">How many calls the guard refused. A subset of <paramref name="Calls"/>.</param>
/// <param name="Failed">How many calls failed or timed out. A subset of <paramref name="Calls"/>.</param>
/// <param name="Unavailable">Whether the source could not be reached for a step, so the agent worked without it.</param>
public sealed record ExternalSourceUsage(string SourceName, int Calls, int Refused, int Failed, bool Unavailable);

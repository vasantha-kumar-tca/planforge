namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>Hours of a task given to one member.</summary>
/// <param name="MemberName">The member's name.</param>
/// <param name="Hours">The hours given.</param>
public sealed record DeckAssignment(string MemberName, decimal Hours);

namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>A team member's load in the plan.</summary>
/// <param name="Name">The member's name.</param>
/// <param name="AvailableHours">The hours the member has over the project.</param>
/// <param name="AssignedHours">The hours given to the member.</param>
/// <param name="UtilisationPercent">The assigned share of the available hours; <see langword="null"/> when the member has no available hours.</param>
public sealed record DeckMember(string Name, decimal AvailableHours, decimal AssignedHours, decimal? UtilisationPercent);

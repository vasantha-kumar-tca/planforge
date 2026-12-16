namespace PlanForge.Application.Models.ResourcePool;

/// <summary>Which team (from the route) and which members it should have (from the body).</summary>
public sealed record SetTeamMembersCommand(Guid TeamId, SetTeamMembersRequest Request);

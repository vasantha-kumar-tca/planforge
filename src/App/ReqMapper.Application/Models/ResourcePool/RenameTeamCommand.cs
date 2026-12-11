namespace ReqMapper.Application.Models.ResourcePool;

/// <summary>Which team to rename (from the route) and to what (from the body).</summary>
public sealed record RenameTeamCommand(Guid TeamId, TeamNameRequest Request);

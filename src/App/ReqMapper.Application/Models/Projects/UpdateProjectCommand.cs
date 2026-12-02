namespace ReqMapper.Application.Models.Projects;

public sealed record UpdateProjectCommand(Guid ProjectId, ProjectRequest Request);

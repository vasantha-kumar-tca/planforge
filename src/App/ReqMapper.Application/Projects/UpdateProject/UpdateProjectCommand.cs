namespace ReqMapper.Application.Projects.UpdateProject;

public sealed record UpdateProjectCommand(Guid ProjectId, ProjectRequest Request);

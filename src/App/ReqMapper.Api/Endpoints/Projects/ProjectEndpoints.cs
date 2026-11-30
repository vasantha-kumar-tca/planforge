using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Http;
using ReqMapper.Application.Projects;
using ReqMapper.Application.Projects.CreateProject;
using ReqMapper.Application.Projects.DeleteProject;
using ReqMapper.Application.Projects.GetProject;
using ReqMapper.Application.Projects.GetProjectRules;
using ReqMapper.Application.Projects.ListProjects;
using ReqMapper.Application.Projects.UpdateProject;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Projects;

/// <summary>The project routes: they bind HTTP to a handler and map its result back. No rules live here.</summary>
internal static class ProjectEndpoints
{
    public const string ProjectsRoute = "/api/projects";

    public static IEndpointRouteBuilder MapProjectEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup(ProjectsRoute).WithTags("Projects");

        group.MapGet("/", ListProjectsAsync).WithName("ListProjects");
        group.MapGet("/rules", GetProjectRules).WithName("GetProjectRules");
        group.MapPost("/", CreateProjectAsync).WithName("CreateProject");
        group.MapGet("/{projectId:guid}", GetProjectAsync).WithName("GetProject");
        group.MapPut("/{projectId:guid}", UpdateProjectAsync).WithName("UpdateProject");
        group.MapDelete("/{projectId:guid}", DeleteProjectAsync).WithName("DeleteProject");

        return app;
    }

    private static async Task<Ok<IReadOnlyList<ProjectSummaryResponse>>> ListProjectsAsync(
        ListProjectsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static Ok<ProjectRulesResponse> GetProjectRules(GetProjectRulesHandler handler) =>
        TypedResults.Ok(handler.Handle());

    private static async Task<Results<Created<ProjectDetailResponse>, ProblemHttpResult>> CreateProjectAsync(
        ProjectRequest request, CreateProjectHandler handler, CancellationToken cancellationToken)
    {
        Result<ProjectDetailResponse> result = await handler.HandleAsync(request, cancellationToken);

        return result.IsSuccess
            ? TypedResults.Created($"{ProjectsRoute}/{result.Value.Id}", result.Value)
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<ProjectDetailResponse>, ProblemHttpResult>> GetProjectAsync(
        Guid projectId, GetProjectHandler handler, CancellationToken cancellationToken)
    {
        Result<ProjectDetailResponse> result = await handler.HandleAsync(new GetProjectQuery(projectId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<ProjectDetailResponse>, ProblemHttpResult>> UpdateProjectAsync(
        Guid projectId, ProjectRequest request, UpdateProjectHandler handler, CancellationToken cancellationToken)
    {
        Result<ProjectDetailResponse> result = await handler.HandleAsync(
            new UpdateProjectCommand(projectId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteProjectAsync(
        Guid projectId, DeleteProjectHandler handler, CancellationToken cancellationToken)
    {
        Result result = await handler.HandleAsync(new DeleteProjectCommand(projectId), cancellationToken);

        return result.IsSuccess ? TypedResults.NoContent() : result.Errors.ToProblem();
    }
}

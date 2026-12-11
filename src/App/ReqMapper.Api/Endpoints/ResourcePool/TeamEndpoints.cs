using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Http;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Services.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.ResourcePool;

/// <summary>The team routes of the resource pool: they bind HTTP to a handler and map its result back. No rules live here.</summary>
internal static class TeamEndpoints
{
    private const string TeamsRoute = "/api/resource-pool/teams";

    public static IEndpointRouteBuilder MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/resource-pool/teams").WithTags("Resource pool");

        group.MapGet("/", ListTeamsAsync).WithName("ListTeams");
        group.MapPost("/", CreateTeamAsync).WithName("CreateTeam");
        group.MapPut("/{teamId:guid}", RenameTeamAsync).WithName("RenameTeam");
        group.MapDelete("/{teamId:guid}", DeleteTeamAsync).WithName("DeleteTeam");
        group.MapPut("/{teamId:guid}/members", SetTeamMembersAsync).WithName("SetTeamMembers");

        return app;
    }

    private static async Task<Ok<IReadOnlyList<TeamResponse>>> ListTeamsAsync(
        ListTeamsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static async Task<Results<Created<TeamResponse>, ProblemHttpResult>> CreateTeamAsync(
        TeamNameRequest request, CreateTeamHandler handler, CancellationToken cancellationToken)
    {
        Result<TeamResponse> result = await handler.HandleAsync(request, cancellationToken);

        return result.IsSuccess
            ? TypedResults.Created($"{TeamsRoute}/{result.Value.Id}", result.Value)
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<TeamResponse>, ProblemHttpResult>> RenameTeamAsync(
        Guid teamId, TeamNameRequest request, RenameTeamHandler handler, CancellationToken cancellationToken)
    {
        Result<TeamResponse> result = await handler.HandleAsync(new RenameTeamCommand(teamId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteTeamAsync(
        Guid teamId, DeleteTeamHandler handler, CancellationToken cancellationToken)
    {
        Result result = await handler.HandleAsync(new DeleteTeamCommand(teamId), cancellationToken);

        return result.IsSuccess ? TypedResults.NoContent() : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<TeamResponse>, ProblemHttpResult>> SetTeamMembersAsync(
        Guid teamId, SetTeamMembersRequest request, SetTeamMembersHandler handler, CancellationToken cancellationToken)
    {
        Result<TeamResponse> result = await handler.HandleAsync(new SetTeamMembersCommand(teamId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}

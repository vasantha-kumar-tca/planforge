using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Http;
using ReqMapper.Application.ResourcePool;
using ReqMapper.Application.ResourcePool.AddTeamMember;
using ReqMapper.Application.ResourcePool.DeleteTeamMember;
using ReqMapper.Application.ResourcePool.GetTeamMember;
using ReqMapper.Application.ResourcePool.GetTeamMemberRules;
using ReqMapper.Application.ResourcePool.ListTeamMembers;
using ReqMapper.Application.ResourcePool.UpdateTeamMember;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.ResourcePool;

/// <summary>The resource pool routes: they bind HTTP to a handler and map its result back. No rules live here.</summary>
internal static class ResourcePoolEndpoints
{
    private const string MembersRoute = "/api/resource-pool/members";

    public static IEndpointRouteBuilder MapResourcePoolEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/resource-pool").WithTags("Resource pool");

        group.MapGet("/members", ListMembersAsync).WithName("ListTeamMembers");
        group.MapGet("/members/{memberId:guid}", GetMemberAsync).WithName("GetTeamMember");
        group.MapPost("/members", AddMemberAsync).WithName("AddTeamMember");
        group.MapPut("/members/{memberId:guid}", UpdateMemberAsync).WithName("UpdateTeamMember");
        group.MapDelete("/members/{memberId:guid}", DeleteMemberAsync).WithName("DeleteTeamMember");
        group.MapGet("/member-rules", GetMemberRules).WithName("GetTeamMemberRules");

        return app;
    }

    private static async Task<Ok<IReadOnlyList<TeamMemberResponse>>> ListMembersAsync(
        ListTeamMembersHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static async Task<Results<Ok<TeamMemberResponse>, ProblemHttpResult>> GetMemberAsync(
        Guid memberId, GetTeamMemberHandler handler, CancellationToken cancellationToken)
    {
        Result<TeamMemberResponse> result = await handler.HandleAsync(new GetTeamMemberQuery(memberId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Created<TeamMemberResponse>, ProblemHttpResult>> AddMemberAsync(
        AddTeamMemberRequest request, AddTeamMemberHandler handler, CancellationToken cancellationToken)
    {
        Result<TeamMemberResponse> result = await handler.HandleAsync(request, cancellationToken);

        return result.IsSuccess
            ? TypedResults.Created($"{MembersRoute}/{result.Value.Id}", result.Value)
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<TeamMemberResponse>, ProblemHttpResult>> UpdateMemberAsync(
        Guid memberId, UpdateTeamMemberRequest request, UpdateTeamMemberHandler handler, CancellationToken cancellationToken)
    {
        Result<TeamMemberResponse> result = await handler.HandleAsync(
            new UpdateTeamMemberCommand(memberId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteMemberAsync(
        Guid memberId, DeleteTeamMemberHandler handler, CancellationToken cancellationToken)
    {
        Result result = await handler.HandleAsync(new DeleteTeamMemberCommand(memberId), cancellationToken);

        return result.IsSuccess ? TypedResults.NoContent() : result.Errors.ToProblem();
    }

    private static Ok<TeamMemberRulesResponse> GetMemberRules(GetTeamMemberRulesHandler handler) =>
        TypedResults.Ok(handler.Handle());
}

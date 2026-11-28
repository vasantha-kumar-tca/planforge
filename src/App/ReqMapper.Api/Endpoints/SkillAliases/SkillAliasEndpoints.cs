using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Http;
using ReqMapper.Application.SkillAliases;
using ReqMapper.Application.SkillAliases.ConfirmSkillAliasGroup;
using ReqMapper.Application.SkillAliases.CreateConfirmedSkillAliasGroup;
using ReqMapper.Application.SkillAliases.DeleteSkillAliasGroup;
using ReqMapper.Application.SkillAliases.GetPoolSkills;
using ReqMapper.Application.SkillAliases.ListSkillAliasGroups;
using ReqMapper.Application.SkillAliases.RejectSkillAliasGroup;
using ReqMapper.Application.SkillAliases.SuggestSkillAliases;
using ReqMapper.Application.SkillAliases.UpdateSkillAliasGroup;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.SkillAliases;

/// <summary>The skill alias routes: they bind HTTP to a handler and map its result back. No rules live here.</summary>
internal static class SkillAliasEndpoints
{
    private const string GroupsRoute = "/api/resource-pool/skill-alias-groups";

    public static IEndpointRouteBuilder MapSkillAliasEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/resource-pool").WithTags("Skill aliases");

        group.MapGet("/skills", GetPoolSkillsAsync).WithName("GetPoolSkills");
        group.MapGet("/skill-alias-groups", ListGroupsAsync).WithName("ListSkillAliasGroups");
        group.MapPost("/skill-alias-groups", CreateGroupAsync).WithName("CreateSkillAliasGroup");
        group.MapPut("/skill-alias-groups/{groupId:guid}", UpdateGroupAsync).WithName("UpdateSkillAliasGroup");
        group.MapDelete("/skill-alias-groups/{groupId:guid}", DeleteGroupAsync).WithName("DeleteSkillAliasGroup");
        group.MapPost("/skill-alias-groups/{groupId:guid}/confirm", ConfirmGroupAsync).WithName("ConfirmSkillAliasGroup");
        group.MapPost("/skill-alias-groups/{groupId:guid}/reject", RejectGroupAsync).WithName("RejectSkillAliasGroup");
        group.MapPost("/skill-alias-groups/suggestions", SuggestAsync).WithName("SuggestSkillAliases");

        return app;
    }

    private static async Task<Ok<PoolSkillsResponse>> GetPoolSkillsAsync(
        GetPoolSkillsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static async Task<Ok<IReadOnlyList<SkillAliasGroupResponse>>> ListGroupsAsync(
        ListSkillAliasGroupsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static async Task<Results<Created<SkillAliasGroupResponse>, ProblemHttpResult>> CreateGroupAsync(
        SkillAliasGroupRequest request, CreateConfirmedSkillAliasGroupHandler handler, CancellationToken cancellationToken)
    {
        Result<SkillAliasGroupResponse> result = await handler.HandleAsync(request, cancellationToken);

        return result.IsSuccess
            ? TypedResults.Created($"{GroupsRoute}/{result.Value.Id}", result.Value)
            : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<SkillAliasGroupResponse>, ProblemHttpResult>> UpdateGroupAsync(
        Guid groupId, SkillAliasGroupRequest request, UpdateSkillAliasGroupHandler handler, CancellationToken cancellationToken)
    {
        Result<SkillAliasGroupResponse> result = await handler.HandleAsync(
            new UpdateSkillAliasGroupCommand(groupId, request), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteGroupAsync(
        Guid groupId, DeleteSkillAliasGroupHandler handler, CancellationToken cancellationToken)
    {
        Result result = await handler.HandleAsync(new DeleteSkillAliasGroupCommand(groupId), cancellationToken);

        return result.IsSuccess ? TypedResults.NoContent() : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<SkillAliasGroupResponse>, ProblemHttpResult>> ConfirmGroupAsync(
        Guid groupId, ConfirmSkillAliasGroupHandler handler, CancellationToken cancellationToken)
    {
        Result<SkillAliasGroupResponse> result = await handler.HandleAsync(
            new ConfirmSkillAliasGroupCommand(groupId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<SkillAliasGroupResponse>, ProblemHttpResult>> RejectGroupAsync(
        Guid groupId, RejectSkillAliasGroupHandler handler, CancellationToken cancellationToken)
    {
        Result<SkillAliasGroupResponse> result = await handler.HandleAsync(
            new RejectSkillAliasGroupCommand(groupId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<Ok<SkillAliasSuggestionsResponse>, ProblemHttpResult>> SuggestAsync(
        SuggestSkillAliasesHandler handler, CancellationToken cancellationToken)
    {
        Result<SkillAliasSuggestionsResponse> result = await handler.HandleAsync(cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}

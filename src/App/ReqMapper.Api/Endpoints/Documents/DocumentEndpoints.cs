using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using ReqMapper.Api.Endpoints.Projects;
using ReqMapper.Api.Http;
using ReqMapper.Application.Documents;
using ReqMapper.Application.Documents.DeleteRequirementsDocument;
using ReqMapper.Application.Documents.GetRequirementsDocument;
using ReqMapper.Application.Documents.UploadRequirementsDocument;
using ReqMapper.Application.Documents.WatchDocumentProgress;
using ReqMapper.Application.Projects.GetProjectRules;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Endpoints.Documents;

/// <summary>The document routes of a project: upload, read, delete and the progress stream. No rules live here.</summary>
internal static class DocumentEndpoints
{
    private const string ProgressEventType = "progress";
    private const string GetDocumentName = "GetRequirementsDocument";

    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup($"{ProjectEndpoints.ProjectsRoute}/{{projectId:guid}}/documents")
            .WithTags("Documents");

        group.MapPost("/", UploadDocumentAsync).WithName("UploadRequirementsDocument");
        group.MapGet("/{documentId:guid}", GetDocumentAsync).WithName(GetDocumentName);
        group.MapDelete("/{documentId:guid}", DeleteDocumentAsync).WithName("DeleteRequirementsDocument");
        group.MapGet("/{documentId:guid}/events", WatchDocumentAsync).WithName("WatchDocumentProgress");

        return app;
    }

    // The body is the file itself (or pasted text with no fileName). It is read as a stream, never buffered here.
    private static async Task<Results<AcceptedAtRoute<DocumentResponse>, ProblemHttpResult>> UploadDocumentAsync(
        Guid projectId,
        string? fileName,
        HttpRequest request,
        UploadRequirementsDocumentHandler handler,
        GetProjectRulesHandler rules,
        CancellationToken cancellationToken)
    {
        SetBodyLimit(request, rules.Handle().MaxFileBytes);

        Result<DocumentResponse> result = await handler.HandleAsync(
            new UploadRequirementsDocumentCommand(projectId, fileName, request.Body, request.ContentLength),
            cancellationToken);

        return result.IsSuccess
            ? TypedResults.AcceptedAtRoute(
                result.Value,
                GetDocumentName,
                new RouteValueDictionary { ["projectId"] = projectId, ["documentId"] = result.Value.Id })
            : result.Errors.ToProblem();
    }

    // The server default (about 30 MB) is below the upload limit. One byte more than the limit lets the
    // use case notice "too large" and answer with its own message instead of a bare server error.
    private static void SetBodyLimit(HttpRequest request, long maxFileBytes)
    {
        IHttpMaxRequestBodySizeFeature? feature = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
        {
            feature.MaxRequestBodySize = maxFileBytes + 1;
        }
    }

    private static async Task<Results<Ok<DocumentResponse>, ProblemHttpResult>> GetDocumentAsync(
        Guid projectId, Guid documentId, GetRequirementsDocumentHandler handler, CancellationToken cancellationToken)
    {
        Result<DocumentResponse> result = await handler.HandleAsync(
            new GetRequirementsDocumentQuery(projectId, documentId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteDocumentAsync(
        Guid projectId, Guid documentId, DeleteRequirementsDocumentHandler handler, CancellationToken cancellationToken)
    {
        Result result = await handler.HandleAsync(
            new DeleteRequirementsDocumentCommand(projectId, documentId), cancellationToken);

        return result.IsSuccess ? TypedResults.NoContent() : result.Errors.ToProblem();
    }

    private static async Task<Results<ServerSentEventsResult<DocumentProgressEvent>, ProblemHttpResult>> WatchDocumentAsync(
        Guid projectId, Guid documentId, WatchDocumentProgressHandler handler, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<DocumentProgress>> result = await handler.HandleAsync(
            new WatchDocumentProgressQuery(projectId, documentId), cancellationToken);

        return result.IsSuccess
            ? TypedResults.ServerSentEvents(result.Value.Select(progress => progress.ToEvent()), ProgressEventType)
            : result.Errors.ToProblem();
    }
}

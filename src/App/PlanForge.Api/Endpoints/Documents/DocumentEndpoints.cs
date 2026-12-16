using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using PlanForge.Api.Endpoints.Projects;
using PlanForge.Api.Http;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Models.Documents;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Services.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Api.Endpoints.Documents;

/// <summary>The document routes of a project: upload, read, delete, file, preview and the progress stream. No rules live here.</summary>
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
        group.MapGet("/{documentId:guid}/file", GetDocumentFileAsync).WithName("GetRequirementsDocumentFile");
        group.MapGet("/{documentId:guid}/preview", GetDocumentPreviewAsync).WithName("GetRequirementsDocumentPreview");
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

    // The original bytes, saved never shown: the headers keep an uploaded .html or .svg from running as a page.
    private static async Task<Results<FileStreamHttpResult, ProblemHttpResult>> GetDocumentFileAsync(
        Guid projectId,
        Guid documentId,
        HttpContext context,
        OpenDocumentFileHandler handler,
        CancellationToken cancellationToken)
    {
        Result<DocumentFile> result = await handler.HandleAsync(
            new OpenDocumentFileQuery(projectId, documentId), cancellationToken);
        if (result.IsFailure)
        {
            return result.Errors.ToProblem();
        }

        DocumentFile file = result.Value;
        AttachmentHeaders.SetSafeDownload(context.Response.Headers, file.FileName);

        return TypedResults.File(file.Content, file.ContentType);
    }

    private static async Task<Results<Ok<DocumentPreviewResponse>, ProblemHttpResult>> GetDocumentPreviewAsync(
        Guid projectId, Guid documentId, GetDocumentPreviewHandler handler, CancellationToken cancellationToken)
    {
        Result<DocumentPreviewResponse> result = await handler.HandleAsync(
            new GetDocumentPreviewQuery(projectId, documentId), cancellationToken);

        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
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

using System.Diagnostics;

namespace ReqMapper.Infrastructure.Telemetry;

/// <summary>
/// The activity sources the host adds. The API listens to them with <c>AddSource("ReqMapper.*")</c>; with no listener
/// every span below is skipped at no cost. Spans carry ids, counts and outcomes, never document text or prompts.
/// </summary>
internal static class AppTelemetry
{
    public const string JobsSourceName = "ReqMapper.Jobs";

    /// <summary>The source of the chat spans written by <c>UseOpenTelemetry</c> in <c>LlmChatClientFactory</c>.</summary>
    public const string LlmSourceName = "ReqMapper.Llm";

    public const string PlanningJobSpanName = "reqmapper.planning.job";
    public const string IngestionDocumentSpanName = "reqmapper.ingestion.document";

    private static readonly ActivitySource _jobs = new(JobsSourceName);

    /// <summary>Starts the span of one planning job inside the trace of its run, so a start and a resume share a trace.</summary>
    public static Activity? StartPlanningJob(Guid runId, string jobKind)
    {
        Activity? span = _jobs.StartActivity(
            PlanningJobSpanName, ActivityKind.Internal, PlanningTraceContext.For(runId));
        span?.SetTag("reqmapper.run.id", runId);
        span?.SetTag("reqmapper.job.kind", jobKind);
        return span;
    }

    /// <summary>Starts the root span of one document's ingestion: every upload is its own trace.</summary>
    public static Activity? StartIngestion(Guid documentId)
    {
        Activity? span = _jobs.StartActivity(IngestionDocumentSpanName, ActivityKind.Internal, parentContext: default);
        span?.SetTag("reqmapper.document.id", documentId);
        return span;
    }

    /// <summary>Tags how the job ended. The error code, never a message, becomes the span's status description.</summary>
    public static void RecordOutcome(Activity? span, string outcome, string? errorCode = null)
    {
        span?.SetTag("reqmapper.job.outcome", outcome);
        if (errorCode is not null)
        {
            span?.SetStatus(ActivityStatusCode.Error, errorCode);
        }
    }
}

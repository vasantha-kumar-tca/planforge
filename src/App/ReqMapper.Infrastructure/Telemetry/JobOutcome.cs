namespace ReqMapper.Infrastructure.Telemetry;

/// <summary>The values of the <c>reqmapper.job.outcome</c> tag on a job span.</summary>
internal static class JobOutcome
{
    /// <summary>The handler ran and recorded its own result on the run or document.</summary>
    public const string Handled = "Handled";

    /// <summary>The handler refused the job; the span carries the error code.</summary>
    public const string NotRun = "NotRun";

    /// <summary>The host stopped, or the document was deleted, while the job ran.</summary>
    public const string Stopped = "Stopped";

    /// <summary>An unexpected exception ended the job; the span carries the exception type.</summary>
    public const string Failed = "Failed";
}

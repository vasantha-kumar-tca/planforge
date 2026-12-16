using System.Diagnostics;

namespace PlanForge.Infrastructure.Telemetry;

/// <summary>
/// The trace of one planning run. The trace ID is the run's GUID, so the job that starts a run and the job that
/// resumes it after approval or a retry land in one trace without storing anything.
/// </summary>
internal static class PlanningTraceContext
{
    private const int GuidByteCount = 16;
    private const int SpanIdOffset = 8;

    public static ActivityContext For(Guid runId)
    {
        Span<byte> bytes = stackalloc byte[GuidByteCount];
        runId.TryWriteBytes(bytes, bigEndian: true, out _);

        return new ActivityContext(
            ActivityTraceId.CreateFromBytes(bytes),
            ActivitySpanId.CreateFromBytes(bytes[SpanIdOffset..]),
            ActivityTraceFlags.Recorded,
            isRemote: true);
    }
}

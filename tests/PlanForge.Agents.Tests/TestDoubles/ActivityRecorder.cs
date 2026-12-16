using System.Diagnostics;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>
/// Records the activities of the library inside one test's own trace. The listener is process-wide, so a test starts a parent span
/// with <see cref="StartParent"/> and reads only the activities that share its trace.
/// </summary>
internal sealed class ActivityRecorder : IDisposable
{
    private readonly ActivitySource _testSource = new("PlanForge.Agents.Tests");

    private readonly List<Activity> _stopped = [];
    private readonly Lock _gate = new();
    private readonly ActivityListener _listener;
    private Activity? _parent;

    public ActivityRecorder()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PlanForgeAgentsTelemetry.ActivitySourceName || source == _testSource,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_gate)
                {
                    _stopped.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    /// <summary>Starts the test's root span. Everything started while it is current joins its trace.</summary>
    public Activity StartParent()
    {
        _parent = _testSource.StartActivity("test.parent") ?? throw new InvalidOperationException("The test listener did not sample the parent span.");

        return _parent;
    }

    /// <summary>The finished library spans of this test's trace.</summary>
    public IReadOnlyList<Activity> Spans
    {
        get
        {
            ActivityTraceId traceId = _parent?.TraceId ?? throw new InvalidOperationException("Call StartParent first.");
            lock (_gate)
            {
                return [.. _stopped.Where(activity => activity.TraceId == traceId && activity.Source.Name == PlanForgeAgentsTelemetry.ActivitySourceName)];
            }
        }
    }

    public void Dispose()
    {
        _parent?.Dispose();
        _listener.Dispose();
        _testSource.Dispose();
    }
}

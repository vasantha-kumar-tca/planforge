using System.Diagnostics;
using ReqMapper.Infrastructure.Telemetry;

namespace ReqMapper.Infrastructure.Tests.Telemetry;

public sealed class PlanningTraceContextTests
{
    [Fact]
    public void The_same_run_always_gets_the_same_trace_so_a_resume_joins_the_start()
    {
        Guid runId = Guid.CreateVersion7();

        PlanningTraceContext.For(runId).TraceId.ShouldBe(PlanningTraceContext.For(runId).TraceId);
    }

    [Fact]
    public void Different_runs_get_different_traces()
    {
        PlanningTraceContext.For(Guid.CreateVersion7()).TraceId
            .ShouldNotBe(PlanningTraceContext.For(Guid.CreateVersion7()).TraceId);
    }

    [Fact]
    public void The_context_is_a_valid_recorded_remote_parent()
    {
        ActivityContext context = PlanningTraceContext.For(Guid.CreateVersion7());

        context.TraceId.ToHexString().ShouldNotBe(new string('0', 32));
        context.SpanId.ToHexString().ShouldNotBe(new string('0', 16));
        context.TraceFlags.ShouldBe(ActivityTraceFlags.Recorded);
        context.IsRemote.ShouldBeTrue();
    }

    [Fact]
    public void The_trace_id_reads_as_the_run_guid_in_hex()
    {
        var runId = Guid.Parse("0190a1b2-c3d4-7e5f-8a6b-7c8d9e0f1a2b");

        PlanningTraceContext.For(runId).TraceId.ToHexString().ShouldBe("0190a1b2c3d47e5f8a6b7c8d9e0f1a2b");
    }
}

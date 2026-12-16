using System.Diagnostics;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Planning;
using PlanForge.Infrastructure.Telemetry;
using PlanForge.Infrastructure.Tests.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Telemetry;

public sealed class JobWorkerSpanTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>, IDisposable
{
    private readonly UserId _owner = TestOwners.Fresh();
    private readonly List<Activity> _spans = [];
    private ActivityListener? _listener;

    [Fact]
    public async Task A_start_job_and_a_resume_job_are_spans_of_the_trace_of_their_run()
    {
        StartListening();
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        host.Workflow.Updates = [new RequirementsAnalysed(PlanningData.Digest), new BlueprintAwaitingReview(PlanningData.Blueprint)];
        await host.SaveCheckpointAsync(_owner, run.Id, timeout.Token);
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Start), timeout.Token);
        await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Resume), timeout.Token);
        await WaitForJobSpansAsync(run.Id.Value, count: 2, timeout.Token);
        await worker.StopAsync(timeout.Token);

        ActivityTraceId expected = PlanningTraceContext.For(run.Id.Value).TraceId;
        List<Activity> jobs = JobSpansOf(run.Id.Value);
        jobs.ShouldAllBe(span => span.TraceId == expected);
        jobs.Select(span => span.GetTagItem("planforge.job.kind")).ShouldBe(["Start", "Resume"], ignoreOrder: true);
        jobs.Single(span => span.GetTagItem("planforge.job.kind") as string == "Start").GetTagItem("planforge.job.outcome").ShouldBe("Handled");
    }

    [Fact]
    public async Task A_document_is_one_new_trace_with_its_id_and_its_outcome()
    {
        StartListening();
        await using IngestionTestHost host = new(database.ConnectionString, database.CreateContext);
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument document = await host.AddDocumentAsync(_owner, "spec.md", "# Billing\n\nInvoices are sent monthly.\n", timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        Task<IReadOnlyList<Application.Contracts.Models.Documents.DocumentProgress>> watching = host.WatchUntilFinishedAsync(document.Id, timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(document.Id, _owner), timeout.Token);
        await watching;
        await WaitForSpanAsync(span => span.OperationName == AppTelemetry.IngestionDocumentSpanName
            && Equals(span.GetTagItem("planforge.document.id"), document.Id.Value), timeout.Token);
        await worker.StopAsync(timeout.Token);

        Activity span = Snapshot().Single(s => s.OperationName == AppTelemetry.IngestionDocumentSpanName
            && Equals(s.GetTagItem("planforge.document.id"), document.Id.Value));
        span.ParentId.ShouldBeNull();
        span.GetTagItem("planforge.job.outcome").ShouldBe("Handled");
    }

    [Fact]
    public async Task A_document_that_changes_under_its_job_is_stopped_not_failed_and_the_span_has_no_error()
    {
        StartListening();
        await using IngestionTestHost host = new(database.ConnectionString, database.CreateContext);
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument document = await host.AddDocumentAsync(_owner, $"gone{ScriptedExtractor.Extension}", ScriptedExtractor.ConcurrencyScript, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new IngestionJob(document.Id, _owner), timeout.Token);
        await WaitForSpanAsync(span => span.OperationName == AppTelemetry.IngestionDocumentSpanName
            && Equals(span.GetTagItem("planforge.document.id"), document.Id.Value), timeout.Token);
        await worker.StopAsync(timeout.Token);

        Activity span = Snapshot().Single(s => s.OperationName == AppTelemetry.IngestionDocumentSpanName
            && Equals(s.GetTagItem("planforge.document.id"), document.Id.Value));
        span.GetTagItem("planforge.job.outcome").ShouldBe("Stopped");
        span.Status.ShouldNotBe(ActivityStatusCode.Error);
    }

    public void Dispose() => _listener?.Dispose();

    private void StartListening()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AppTelemetry.JobsSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                lock (_spans)
                {
                    _spans.Add(span);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    private List<Activity> Snapshot()
    {
        lock (_spans)
        {
            return [.. _spans];
        }
    }

    private List<Activity> JobSpansOf(Guid runId) =>
        [.. Snapshot().Where(span => span.OperationName == AppTelemetry.PlanningJobSpanName && Equals(span.GetTagItem("planforge.run.id"), runId))];

    private async Task WaitForJobSpansAsync(Guid runId, int count, CancellationToken cancellationToken)
    {
        while (JobSpansOf(runId).Count < count)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }
    }

    private async Task WaitForSpanAsync(Func<Activity, bool> match, CancellationToken cancellationToken)
    {
        while (!Snapshot().Any(match))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }
    }

    private async Task<PlanningRun> SaveRunningRunAsync(CancellationToken cancellationToken)
    {
        Project project = await PlanningData.SaveProjectAsync(database, _owner, cancellationToken);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, cancellationToken);
        return run;
    }
}

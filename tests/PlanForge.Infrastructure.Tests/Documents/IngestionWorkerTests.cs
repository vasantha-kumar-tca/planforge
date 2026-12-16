using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Tests.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class IngestionWorkerTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private const string Specification = "# Billing\n\nInvoices are sent monthly.\n\n## Payments\n\nCustomers pay by card.\n";

    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_markdown_file_is_processed_to_ready_with_its_chunks_and_every_stage_is_published_in_order()
    {
        await using IngestionTestHost host = NewHost();
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument document = await host.AddDocumentAsync(_owner, "spec.md", Specification, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        Task<IReadOnlyList<DocumentProgress>> watching = host.WatchUntilFinishedAsync(document.Id, timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(document.Id, _owner), timeout.Token);
        IReadOnlyList<DocumentProgress> published = await watching;
        await worker.StopAsync(timeout.Token);

        published.Select(progress => progress.Status).Distinct().ShouldBe(
            [DocumentStatus.Checking, DocumentStatus.Extracting, DocumentStatus.Chunking, DocumentStatus.Ready]);
        published[^1].ChunkCount.ShouldNotBeNull().ShouldBeGreaterThan(0);

        RequirementsDocument stored = (await host.LoadAsync(_owner, document.Id, timeout.Token)).ShouldNotBeNull();
        stored.Status.ShouldBe(DocumentStatus.Ready);
        stored.Format.ShouldBe(Domain.Documents.DocumentFormat.Markdown);
        stored.ChunkCount.ShouldBe(published[^1].ChunkCount);
        (await host.CountChunksAsync(_owner, document.Id, timeout.Token)).ShouldBe(stored.ChunkCount.GetValueOrDefault());
    }

    [Fact]
    public async Task The_ready_state_is_already_saved_when_it_is_published()
    {
        await using IngestionTestHost host = NewHost();
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument document = await host.AddDocumentAsync(_owner, "spec.md", Specification, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);
        await using ProgressSubscription<DocumentProgress> subscription = host.Feed.Subscribe(document.Id);

        await host.Scheduler.ScheduleAsync(new IngestionJob(document.Id, _owner), timeout.Token);
        await foreach (DocumentProgress progress in subscription.ReadAllAsync(timeout.Token))
        {
            RequirementsDocument stored = (await host.LoadAsync(_owner, document.Id, timeout.Token)).ShouldNotBeNull();
            ((int)stored.Status).ShouldBeGreaterThanOrEqualTo((int)progress.Status);
        }

        await worker.StopAsync(timeout.Token);
    }

    [Fact]
    public async Task Stopping_the_active_job_ends_it_and_leaves_its_status_and_the_queue_keeps_running()
    {
        await using IngestionTestHost host = NewHost();
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument hanging = await host.AddDocumentAsync(_owner, $"stuck{ScriptedExtractor.Extension}", ScriptedExtractor.BlockScript, timeout.Token);
        RequirementsDocument next = await host.AddDocumentAsync(_owner, "spec.md", Specification, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(hanging.Id, _owner), timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(next.Id, _owner), timeout.Token);
        await host.Scripted.Blocked.WaitAsync(timeout.Token);

        Task<IReadOnlyList<DocumentProgress>> watching = host.WatchUntilFinishedAsync(next.Id, timeout.Token);
        await host.ActiveJobs.StopProcessingAsync(hanging.Id, timeout.Token);
        await watching;
        await worker.StopAsync(timeout.Token);

        (await host.LoadAsync(_owner, hanging.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Extracting);
        (await host.LoadAsync(_owner, next.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task A_queued_job_whose_document_is_gone_is_skipped_and_the_next_job_runs()
    {
        await using IngestionTestHost host = NewHost();
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument document = await host.AddDocumentAsync(_owner, "spec.md", Specification, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        Task<IReadOnlyList<DocumentProgress>> watching = host.WatchUntilFinishedAsync(document.Id, timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(DocumentId.New(), _owner), timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(document.Id, _owner), timeout.Token);
        await watching;
        await worker.StopAsync(timeout.Token);

        (await host.LoadAsync(_owner, document.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task An_unexpected_exception_fails_only_that_document_with_the_processing_error_and_the_queue_keeps_running()
    {
        await using IngestionTestHost host = NewHost();
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument broken = await host.AddDocumentAsync(_owner, $"bad{ScriptedExtractor.Extension}", ScriptedExtractor.ThrowScript, timeout.Token);
        RequirementsDocument next = await host.AddDocumentAsync(_owner, "spec.md", Specification, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        Task<IReadOnlyList<DocumentProgress>> watchingBroken = host.WatchUntilFinishedAsync(broken.Id, timeout.Token);
        Task<IReadOnlyList<DocumentProgress>> watchingNext = host.WatchUntilFinishedAsync(next.Id, timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(broken.Id, _owner), timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(next.Id, _owner), timeout.Token);
        IReadOnlyList<DocumentProgress> brokenProgress = await watchingBroken;
        await watchingNext;
        await worker.StopAsync(timeout.Token);

        brokenProgress[^1].Failure.ShouldBe(new DocumentFailure(DocumentErrors.ProcessingError.Code, DocumentErrors.ProcessingError.Message));
        (await host.LoadAsync(_owner, broken.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Failed);
        (await host.CountChunksAsync(_owner, broken.Id, timeout.Token)).ShouldBe(0);
        (await host.LoadAsync(_owner, next.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task A_cancellation_that_is_not_the_jobs_own_fails_that_document_and_the_queue_keeps_running()
    {
        await using IngestionTestHost host = NewHost();
        using CancellationTokenSource timeout = IngestionTestHost.WithTimeout(TestContext.Current.CancellationToken);
        RequirementsDocument timedOut = await host.AddDocumentAsync(_owner, $"slow{ScriptedExtractor.Extension}", ScriptedExtractor.ForeignCancellationScript, timeout.Token);
        RequirementsDocument next = await host.AddDocumentAsync(_owner, "spec.md", Specification, timeout.Token);
        using IngestionWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        Task<IReadOnlyList<DocumentProgress>> watchingTimedOut = host.WatchUntilFinishedAsync(timedOut.Id, timeout.Token);
        Task<IReadOnlyList<DocumentProgress>> watchingNext = host.WatchUntilFinishedAsync(next.Id, timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(timedOut.Id, _owner), timeout.Token);
        await host.Scheduler.ScheduleAsync(new IngestionJob(next.Id, _owner), timeout.Token);
        await watchingTimedOut;
        await watchingNext;
        await worker.StopAsync(timeout.Token);

        (await host.LoadAsync(_owner, timedOut.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Failed);
        (await host.LoadAsync(_owner, next.Id, timeout.Token)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Ready);
    }

    private IngestionTestHost NewHost() => new(database.ConnectionString, database.CreateContext);
}

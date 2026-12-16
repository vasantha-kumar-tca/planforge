using PlanForge.Domain.Documents;
using PlanForge.Infrastructure.Documents;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class ActiveIngestionJobsTests
{
    private readonly ActiveIngestionJobs _jobs = new();
    private readonly DocumentId _id = DocumentId.New();

    [Fact]
    public async Task Stopping_the_running_document_cancels_its_token_and_returns_only_when_the_run_is_disposed()
    {
        ActiveIngestionRun run = _jobs.Begin(_id, CancellationToken.None);

        Task stopping = _jobs.StopProcessingAsync(_id, TestContext.Current.CancellationToken);

        run.Token.IsCancellationRequested.ShouldBeTrue();
        stopping.IsCompleted.ShouldBeFalse();
        run.Dispose();
        await stopping.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Stopping_another_document_returns_at_once_and_leaves_the_run_alone()
    {
        using ActiveIngestionRun run = _jobs.Begin(_id, CancellationToken.None);

        await _jobs.StopProcessingAsync(DocumentId.New(), TestContext.Current.CancellationToken);

        run.Token.IsCancellationRequested.ShouldBeFalse();
    }

    [Fact]
    public async Task Stopping_when_nothing_runs_returns_at_once()
    {
        await _jobs.StopProcessingAsync(_id, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Stopping_after_the_run_has_ended_returns_at_once()
    {
        _jobs.Begin(_id, CancellationToken.None).Dispose();

        await _jobs.StopProcessingAsync(_id, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void The_run_is_cancelled_when_the_host_stops()
    {
        using var hostStopping = new CancellationTokenSource();
        using ActiveIngestionRun run = _jobs.Begin(_id, hostStopping.Token);

        hostStopping.Cancel();

        run.Token.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public void A_second_run_cannot_begin_before_the_first_has_ended()
    {
        using ActiveIngestionRun run = _jobs.Begin(_id, CancellationToken.None);

        Should.Throw<InvalidOperationException>(() => _jobs.Begin(DocumentId.New(), CancellationToken.None));
    }

    [Fact]
    public void A_new_run_can_begin_once_the_previous_one_is_disposed()
    {
        _jobs.Begin(_id, CancellationToken.None).Dispose();

        using ActiveIngestionRun next = _jobs.Begin(DocumentId.New(), CancellationToken.None);

        next.Token.IsCancellationRequested.ShouldBeFalse();
    }
}

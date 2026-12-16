using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class ChannelIngestionJobSchedulerTests
{
    private readonly ChannelIngestionJobScheduler _scheduler = new();

    [Fact]
    public async Task Jobs_come_out_in_the_order_they_were_scheduled()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        IngestionJob[] jobs = [.. Enumerable.Range(0, 5).Select(_ => new IngestionJob(DocumentId.New(), TestOwners.Fresh()))];

        foreach (IngestionJob job in jobs)
        {
            await _scheduler.ScheduleAsync(job, ct);
        }

        List<IngestionJob> taken = [];
        while (_scheduler.Reader.TryRead(out IngestionJob? job))
        {
            taken.Add(job);
        }

        taken.ShouldBe(jobs);
    }

    [Fact]
    public async Task A_reader_waiting_for_a_job_receives_it_when_it_is_scheduled()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var job = new IngestionJob(DocumentId.New(), TestOwners.Fresh());
        ValueTask<IngestionJob> waiting = _scheduler.Reader.ReadAsync(ct);

        await _scheduler.ScheduleAsync(job, ct);

        (await waiting).ShouldBe(job);
    }
}

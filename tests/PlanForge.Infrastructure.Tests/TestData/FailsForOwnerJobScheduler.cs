using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Domain.Ownership;
using PlanForge.Infrastructure.Planning;

namespace PlanForge.Infrastructure.Tests.TestData;

/// <summary>Fails with an unexpected exception for one owner's jobs and queues every other job normally.</summary>
internal sealed class FailsForOwnerJobScheduler(UserId brokenOwner, ChannelPlanningJobScheduler inner) : IPlanningJobScheduler
{
    public ValueTask ScheduleAsync(PlanningJob job, CancellationToken cancellationToken) =>
        job.OwnerId == brokenOwner
            ? throw new InvalidOperationException("The queue is broken.")
            : inner.ScheduleAsync(job, cancellationToken);
}

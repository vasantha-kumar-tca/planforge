using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Planning;

public sealed class FailPlanningRunHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly FailPlanningRunHandler _handler;

    public FailPlanningRunHandlerTests() => _handler = new FailPlanningRunHandler(_runs, new FakeTimeProvider());

    [Fact]
    public async Task A_running_run_is_failed_as_unexpected_and_saved()
    {
        PlanningRun run = PlanningRunBuilder.Running();
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);

        Result result = await HandleAsync(run.Id.Value);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Failed);
        run.Failure.ShouldNotBeNull().Code.ShouldBe("Unexpected");
        await _runs.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_run_that_is_not_running_cannot_be_failed()
    {
        PlanningRun run = PlanningRunBuilder.Running();
        run.CompletePlan(DateTimeOffset.UnixEpoch);
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);

        Result result = await HandleAsync(run.Id.Value);

        result.IsFailure.ShouldBeTrue();
        await _runs.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result result = await HandleAsync(Guid.NewGuid());

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private Task<Result> HandleAsync(Guid runId) =>
        _handler.HandleAsync(new FailPlanningRunCommand(runId), TestContext.Current.CancellationToken);
}

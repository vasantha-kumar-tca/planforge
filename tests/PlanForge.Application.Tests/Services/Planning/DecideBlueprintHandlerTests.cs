using Microsoft.Extensions.Time.Testing;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Planning;

public sealed class DecideBlueprintHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanningJobScheduler _scheduler = Substitute.For<IPlanningJobScheduler>();
    private readonly RecordingPlanningProgressPublisher _publisher = new();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now);
    private readonly ProjectId _projectId = ProjectId.New();

    public DecideBlueprintHandlerTests()
    {
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
    }

    [Fact]
    public async Task Approving_resumes_the_run_saves_it_and_queues_a_job_with_the_trimmed_swaps()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(run, new BlueprintSwapInput(" Backend ", " Go ", " Go ", false));

        result.Value.RunId.ShouldBe(run.Id.Value);
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.Stage.ShouldBe(PlanningRunStage.ApplyingDecision);
        _publisher.Published.ShouldHaveSingleItem().Status.ShouldBe(nameof(PlanningRunStatus.Running));
        await _scheduler.Received(1).ScheduleAsync(
            Arg.Is<PlanningJob>(job => job.RunId == run.Id
                && job.Kind == PlanningJobKind.BlueprintDecision
                && job.Decision != null
                && job.Decision.Swaps.Single() == new ChoiceSwap("Backend", "Go", "Go", false)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Approving_without_swaps_queues_an_empty_decision()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(run);

        result.IsSuccess.ShouldBeTrue();
        await _scheduler.Received(1).ScheduleAsync(
            Arg.Is<PlanningJob>(job => job.Decision != null && job.Decision.Swaps.Count == 0), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_swap_of_a_mandated_choice_needs_the_confirmation()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(run, new BlueprintSwapInput("Database", "MySQL", "MySQL", false));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Planning.MandatedSwapNotConfirmed");
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task A_confirmed_swap_of_a_mandated_choice_is_accepted_whatever_the_case_of_the_layer()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(run, new BlueprintSwapInput("database", "MySQL", "MySQL", true));

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_swap_of_a_layer_the_blueprint_does_not_have_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(run, new BlueprintSwapInput("Messaging", "Kafka", "Kafka", false));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Planning.UnknownBlueprintLayer");
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task A_swap_without_a_technology_fails_validation()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(run, new BlueprintSwapInput("Backend", " ", "Go", false));

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Validation);
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task Two_swaps_of_one_layer_fail_validation()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<PlanningRunAccepted> result = await HandleAsync(
            run, new BlueprintSwapInput("Backend", "Go", "Go", false), new BlueprintSwapInput("backend", "Java", "Java", false));

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Validation);
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task A_run_that_is_not_waiting_for_the_review_is_a_conflict()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<PlanningRunAccepted> result = await HandleAsync(run);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotAwaitingReview);
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task A_run_that_needed_clarification_has_no_blueprint_to_decide_on()
    {
        PlanningRun run = Given(PlanningRunBuilder.NeedingClarification(_projectId));

        Result<PlanningRunAccepted> result = await HandleAsync(run);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotAwaitingReview);
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task A_run_without_a_stored_blueprint_has_no_blueprint_yet()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));

        Result<PlanningRunAccepted> result = await HandleAsync(run);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoBlueprintYet);
    }

    [Fact]
    public async Task Another_running_run_in_the_project_blocks_the_decision()
    {
        PlanningRun run = GivenRunAwaitingReview();
        _runs.HasRunningRunAsync(_projectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanningRunAccepted> result = await HandleAsync(run);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        await NothingHappenedAsync(run);
    }

    [Fact]
    public async Task Losing_the_race_for_the_running_slot_is_a_conflict()
    {
        PlanningRun run = GivenRunAwaitingReview();
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Result<PlanningRunAccepted> result = await HandleAsync(run);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        _publisher.Published.ShouldBeEmpty();
        await _scheduler.DidNotReceive().ScheduleAsync(Arg.Any<PlanningJob>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result<PlanningRunAccepted> result = await Handler().HandleAsync(
            new DecideBlueprintCommand(_projectId.Value, Guid.NewGuid(), []), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private DecideBlueprintHandler Handler() =>
        new(_runs, _scheduler, PlanningRunPresenterBuilder.Create(_runs, _publisher), _time);

    private Task<Result<PlanningRunAccepted>> HandleAsync(PlanningRun run, params BlueprintSwapInput[] swaps) =>
        Handler().HandleAsync(new DecideBlueprintCommand(_projectId.Value, run.Id.Value, swaps), TestContext.Current.CancellationToken);

    private PlanningRun GivenRunAwaitingReview()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>())
            .Returns(new StoredBlueprint(PlanningUpdates.Blueprint, null, null));
        return run;
    }

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }

    private async Task NothingHappenedAsync(PlanningRun run)
    {
        run.Stage.ShouldNotBe(PlanningRunStage.ApplyingDecision);
        _publisher.Published.ShouldBeEmpty();
        await _runs.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
        await _scheduler.DidNotReceive().ScheduleAsync(Arg.Any<PlanningJob>(), Arg.Any<CancellationToken>());
    }
}

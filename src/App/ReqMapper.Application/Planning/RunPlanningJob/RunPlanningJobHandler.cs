using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Projects;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;
using LibraryRunId = ReqMapper.Agents.Abstractions.Planning.PlanningRunId;
using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Application.Planning.RunPlanningJob;

/// <summary>
/// Runs one planning job: starts the workflow, resumes it from its checkpoint, applies the user's blueprint
/// decision, or retries a failed run, and applies each update the workflow reports to the run. Every change is
/// saved and then published to the watchers. The digest is saved the moment the analysis ends, so it stays
/// readable whatever happens next. A proposed or approved blueprint is applied once the update stream has
/// ended (the workflow may write a last checkpoint after reporting it): the run pauses for the review, or the
/// approval is saved and the run's checkpoints are deleted, in one transaction. A failure the workflow reports
/// fails the run and keeps its checkpoints. An unexpected exception also fails the run, with a message for the
/// user and the detail in the log. Cancellation (the host stopping) propagates and leaves the run as it is, so
/// startup recovery can resume it.
/// </summary>
public sealed class RunPlanningJobHandler(
    IPlanningRunRepository runs,
    IProjectRepository projects,
    IPlanningWorkflow workflow,
    PlanningRunPresenter presenter,
    TimeProvider timeProvider,
    ILogger<RunPlanningJobHandler> logger)
{
    private const string UnexpectedMessage = "Planning stopped because of an unexpected error. Start a new run.";
    private const string NoResultMessage = "Planning ended without a result. Start a new run.";

    public async Task<Result> HandleAsync(RunPlanningJobCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlanningRun? run = command.RunId == Guid.Empty
            ? null
            : await runs.FindAsync(new PlanningRunId(command.RunId), cancellationToken);
        if (run is null)
        {
            return Result.Failure(PlanningRunErrors.RunNotFound);
        }

        if (run.Status != PlanningRunStatus.Running)
        {
            return Result.Failure(PlanningRunErrors.InvalidStatusChange(run.Status, PlanningRunStatus.Running));
        }

        try
        {
            return await ApplyUpdatesAsync(run, command, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Top-level boundary of a job: whatever went wrong, the run must not stay "running" for a user watching it.
            PlanningLog.UnexpectedFailure(logger, exception, run.Id.Value);
            return await FailAsync(run, FailureCode.Unexpected.ToString(), UnexpectedMessage, cancellationToken);
        }
    }

    private async Task<Result> ApplyUpdatesAsync(PlanningRun run, RunPlanningJobCommand command, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<PlanningUpdate>> opened = await OpenAsync(run, command, cancellationToken);
        if (opened.IsFailure)
        {
            return Result.Failure(opened.Errors);
        }

        TechBlueprint? proposed = null;
        TechBlueprint? approved = null;
        await foreach (PlanningUpdate update in opened.Value.WithCancellation(cancellationToken))
        {
            switch (update)
            {
                case BlueprintAwaitingReview awaiting:
                    proposed = awaiting.Blueprint;
                    continue;
                case BlueprintApproved approval:
                    approved = approval.Blueprint;
                    continue;
            }

            Result applied = await ApplyAsync(run, update, cancellationToken);
            if (applied.IsFailure)
            {
                return applied;
            }
        }

        if (run.Status != PlanningRunStatus.Running)
        {
            return Result.Success();
        }

        if (proposed is not null)
        {
            return await PauseForReviewAsync(run, proposed, cancellationToken);
        }

        return approved is null
            ? await FailAsync(run, FailureCode.Unexpected.ToString(), NoResultMessage, cancellationToken)
            : await ApproveAsync(run, approved, cancellationToken);
    }

    private async Task<Result<IAsyncEnumerable<PlanningUpdate>>> OpenAsync(
        PlanningRun run, RunPlanningJobCommand command, CancellationToken cancellationToken)
    {
        var libraryRunId = new LibraryRunId(run.Id.Value);
        var resume = new ResumePlanning(libraryRunId, run.MapParallelism);

        switch (command.Kind)
        {
            case PlanningJobKind.Resume:
                return Result.Success(workflow.ResumeAfterInterruptionAsync(resume, cancellationToken));
            case PlanningJobKind.Retry:
                return Result.Success(workflow.RetryFailedRunAsync(resume, cancellationToken));
            case PlanningJobKind.BlueprintDecision:
                BlueprintDecision decision = command.Decision
                    ?? throw new InvalidOperationException("A blueprint decision job needs the decision.");
                return Result.Success(workflow.ResumeWithBlueprintDecisionAsync(resume, decision, cancellationToken));
            default:
                return await OpenStartAsync(run, libraryRunId, cancellationToken);
        }
    }

    private async Task<Result<IAsyncEnumerable<PlanningUpdate>>> OpenStartAsync(
        PlanningRun run, LibraryRunId libraryRunId, CancellationToken cancellationToken)
    {
        Project? project = await projects.FindAsync(run.ProjectId, cancellationToken);
        if (project is null)
        {
            return Result.Failure<IAsyncEnumerable<PlanningUpdate>>(ProjectErrors.ProjectNotFound);
        }

        List<Guid> documentIds = [.. run.DocumentIds.Select(id => id.Value)];
        var request = new StartPlanning(
            libraryRunId, new ProjectRef(run.ProjectId.Value, documentIds), project.DurationWeeks, run.MapParallelism);
        return Result.Success(workflow.StartAsync(request, cancellationToken));
    }

    private Task<Result> ApplyAsync(PlanningRun run, PlanningUpdate update, CancellationToken cancellationToken) => update switch
    {
        StageProgressed progressed => RecordProgressAsync(run, progressed, cancellationToken),
        RequirementsAnalysed analysed => SaveDigestAsync(run, analysed.Digest, cancellationToken),
        RunFailed failed => FailRunAsync(run, failed, cancellationToken),
        _ => throw new InvalidOperationException($"Unknown planning update {update.GetType().Name}."),
    };

    private async Task<Result> RecordProgressAsync(PlanningRun run, StageProgressed progressed, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        // Chunk counts belong to the analysis; the later stages only change the stage.
        Result recorded = progressed.Stage == PlanningStage.Analysing
            ? run.RecordProgress(PlanningRunStage.Analysing, progressed.Done, progressed.Total, now)
            : run.EnterStage(ToRunStage(progressed.Stage), now);

        return await SaveAndPublishAsync(run, recorded, cancellationToken);
    }

    private async Task<Result> SaveDigestAsync(PlanningRun run, RequirementsDigest digest, CancellationToken cancellationToken)
    {
        // A resumed or retried run reports the digest again; the first one stays.
        if (await runs.FindDigestAsync(run.Id, cancellationToken) is null)
        {
            runs.AddDigest(run.Id, digest);
            await runs.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }

    private async Task<Result> PauseForReviewAsync(PlanningRun run, TechBlueprint blueprint, CancellationToken cancellationToken)
    {
        Result paused = run.AwaitBlueprintReview(timeProvider.GetUtcNow());
        if (paused.IsFailure)
        {
            return paused;
        }

        await runs.StoreProposedBlueprintAsync(run.Id, blueprint, cancellationToken);
        await runs.SaveChangesAsync(cancellationToken);
        await presenter.PublishAsync(run, cancellationToken);
        return Result.Success();
    }

    private async Task<Result> ApproveAsync(PlanningRun run, TechBlueprint blueprint, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        Result approved = run.ApproveBlueprint(now);
        if (approved.IsFailure)
        {
            return approved;
        }

        await runs.StoreApprovedBlueprintAsync(run.Id, blueprint, now, cancellationToken);
        await runs.SaveFinishedRunAsync(run.Id, cancellationToken);
        await presenter.PublishAsync(run, cancellationToken);
        return Result.Success();
    }

    private Task<Result> FailRunAsync(PlanningRun run, RunFailed failed, CancellationToken cancellationToken)
    {
        PlanningLog.RunFailed(logger, run.Id.Value, failed.Code.ToString(), failed.Message);
        return FailAsync(run, failed.Code.ToString(), failed.Message, cancellationToken);
    }

    private async Task<Result> FailAsync(PlanningRun run, string code, string message, CancellationToken cancellationToken) =>
        await SaveAndPublishAsync(run, run.Fail(code, message, timeProvider.GetUtcNow()), cancellationToken);

    private async Task<Result> SaveAndPublishAsync(PlanningRun run, Result changed, CancellationToken cancellationToken)
    {
        if (changed.IsFailure)
        {
            return changed;
        }

        await runs.SaveChangesAsync(cancellationToken);
        await presenter.PublishAsync(run, cancellationToken);
        return Result.Success();
    }

    private static PlanningRunStage ToRunStage(PlanningStage stage) => stage switch
    {
        PlanningStage.Analysing => PlanningRunStage.Analysing,
        PlanningStage.DesigningBlueprint => PlanningRunStage.DesigningBlueprint,
        PlanningStage.ApplyingDecision => PlanningRunStage.ApplyingDecision,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown planning stage."),
    };
}

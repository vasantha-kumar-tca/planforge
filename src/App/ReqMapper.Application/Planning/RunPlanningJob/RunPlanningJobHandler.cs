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
/// Runs one planning job: starts the workflow or resumes it from its checkpoint, and applies each
/// update it reports to the run. Progress is saved as it comes. A finished analysis is applied once the
/// update stream has ended (the workflow may write a last checkpoint after reporting it): the digest,
/// the Completed status and the deletion of the run's checkpoints are saved in one transaction. A failure the workflow
/// reports fails the run and keeps its checkpoints. An unexpected exception also fails the run, with
/// a message for the user and the detail in the log. Cancellation (the host stopping) propagates and
/// leaves the run as it is, so startup recovery can resume it.
/// </summary>
public sealed class RunPlanningJobHandler(
    IPlanningRunRepository runs,
    IProjectRepository projects,
    IPlanningWorkflow workflow,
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
            return await ApplyUpdatesAsync(run, command.Kind, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Top-level boundary of a job: whatever went wrong, the run must not stay "running" for a user watching it.
            PlanningLog.UnexpectedFailure(logger, exception, run.Id.Value);
            return await FailAsync(run, FailureCode.Unexpected.ToString(), UnexpectedMessage, cancellationToken);
        }
    }

    private async Task<Result> ApplyUpdatesAsync(PlanningRun run, PlanningJobKind kind, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<PlanningUpdate>> opened = await OpenAsync(run, kind, cancellationToken);
        if (opened.IsFailure)
        {
            return Result.Failure(opened.Errors);
        }

        RequirementsDigest? digest = null;
        await foreach (PlanningUpdate update in opened.Value.WithCancellation(cancellationToken))
        {
            if (update is RequirementsAnalysed analysed)
            {
                // The run is completed only after the stream has ended: the workflow can still write its last checkpoint.
                digest = analysed.Digest;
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

        return digest is null
            ? await FailAsync(run, FailureCode.Unexpected.ToString(), NoResultMessage, cancellationToken)
            : await CompleteAsync(run, digest, cancellationToken);
    }

    private async Task<Result<IAsyncEnumerable<PlanningUpdate>>> OpenAsync(
        PlanningRun run, PlanningJobKind kind, CancellationToken cancellationToken)
    {
        var libraryRunId = new LibraryRunId(run.Id.Value);
        if (kind == PlanningJobKind.Resume)
        {
            return Result.Success(workflow.ResumeAfterInterruptionAsync(
                new ResumePlanning(libraryRunId, run.MapParallelism), cancellationToken));
        }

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
        RunFailed failed => FailRunAsync(run, failed, cancellationToken),
        _ => throw new InvalidOperationException($"Unknown planning update {update.GetType().Name}."),
    };

    private async Task<Result> RecordProgressAsync(PlanningRun run, StageProgressed progressed, CancellationToken cancellationToken)
    {
        Result recorded = run.RecordProgress(ToRunStage(progressed.Stage), progressed.Done, progressed.Total, timeProvider.GetUtcNow());
        if (recorded.IsFailure)
        {
            return recorded;
        }

        await runs.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result> CompleteAsync(PlanningRun run, RequirementsDigest digest, CancellationToken cancellationToken)
    {
        Result completed = run.Complete(timeProvider.GetUtcNow());
        if (completed.IsFailure)
        {
            return completed;
        }

        runs.AddDigest(run.Id, digest);
        await runs.SaveCompletedRunAsync(run.Id, cancellationToken);
        return Result.Success();
    }

    private Task<Result> FailRunAsync(PlanningRun run, RunFailed failed, CancellationToken cancellationToken)
    {
        PlanningLog.RunFailed(logger, run.Id.Value, failed.Code.ToString(), failed.Message);
        return FailAsync(run, failed.Code.ToString(), failed.Message, cancellationToken);
    }

    private async Task<Result> FailAsync(PlanningRun run, string code, string message, CancellationToken cancellationToken)
    {
        Result failed = run.Fail(code, message, timeProvider.GetUtcNow());
        if (failed.IsFailure)
        {
            return failed;
        }

        await runs.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private static PlanningRunStage ToRunStage(PlanningStage stage) => stage switch
    {
        PlanningStage.Analysing => PlanningRunStage.Analysing,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown planning stage."),
    };
}

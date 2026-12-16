using Microsoft.Extensions.Logging;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Contracts.Handlers.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Helpers.ExternalTools;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;
using LibraryRunId = PlanForge.Agents.Abstractions.Planning.PlanningRunId;
using PlanningRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Application.Services.Planning;

/// <summary>
/// Runs one planning job: starts the workflow, resumes it from its checkpoint, applies the user's blueprint
/// decision, or retries a failed run, and applies each update the workflow reports to the run. Every change is
/// saved and then published to the watchers. The digest is saved the moment the analysis ends, so it stays
/// readable whatever happens next, and the approved blueprint is saved the moment the user's approval is
/// reported, because the run goes on to plan the tasks. A proposed blueprint or a proposed plan is applied once
/// the update stream has ended (the workflow may write a last checkpoint after reporting it): the run pauses for
/// the review, or the Gap and Risk Reviewer explains the plan's risks (a failure there only leaves version 1 without that review) and the run is completed with plan version 1 and its checkpoints are deleted, in one transaction. A failure the workflow reports
/// fails the run and keeps its checkpoints. An unexpected exception also fails the run, with a message for the
/// user and the detail in the log. Cancellation (the host stopping) propagates and leaves the run as it is, so
/// startup recovery can resume it.
/// </summary>
public sealed class RunPlanningJobHandler(
    IPlanningRunRepository runs,
    IProjectRepository projects,
    IPlanVersionRepository plans,
    IPlanningWorkflow workflow,
    AllocationPolicy allocationPolicy,
    IRiskReviewer riskReviewer,
    PlanRiskFinder riskFinder,
    PlanningRunPresenter presenter,
    TimeProvider timeProvider,
    ILogger<RunPlanningJobHandler> logger) : IRunPlanningJobHandler
{
    private const string UnexpectedMessage = "Planning stopped because of an unexpected error. Start a new run.";
    private const string NoResultMessage = "Planning ended without a result. Start a new run.";
    private const string PlanNumberTakenMessage = "The plan could not be saved because another change took its version number. Start a new run.";
    private const int MaxPlanNumberRetries = 1;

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
            return await FailAsSavedAsync(run.Id, cancellationToken);
        }
    }

    // The run in memory may already have left "running" in a change that was never saved, and then it refuses to fail.
    // So the stored run is failed instead. A stored run that is no longer running was saved before the exception: it stands.
    private async Task<Result> FailAsSavedAsync(PlanningRunId runId, CancellationToken cancellationToken)
    {
        PlanningRun? saved = await runs.ReloadAsync(runId, cancellationToken);
        if (saved is null)
        {
            return Result.Failure(PlanningRunErrors.RunNotFound);
        }

        return saved.Status == PlanningRunStatus.Running
            ? await FailAsync(saved, FailureCode.Unexpected.ToString(), UnexpectedMessage, cancellationToken)
            : Result.Success();
    }

    private async Task<Result> ApplyUpdatesAsync(PlanningRun run, RunPlanningJobCommand command, CancellationToken cancellationToken)
    {
        Result<IAsyncEnumerable<PlanningUpdate>> opened = await OpenAsync(run, command, cancellationToken);
        if (opened.IsFailure)
        {
            return Result.Failure(opened.Errors);
        }

        TechBlueprint? proposed = null;
        PlanProposal? plan = null;
        ClarificationRequested? clarification = null;
        await foreach (PlanningUpdate update in opened.Value.WithCancellation(cancellationToken))
        {
            switch (update)
            {
                case BlueprintAwaitingReview awaiting:
                    proposed = awaiting.Blueprint;
                    continue;
                case PlanProposed planned:
                    plan = planned.Proposal;
                    continue;
                case ClarificationRequested requested:
                    clarification = requested;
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

        // The scope check ends the run before any analysis, so a clarification never comes with a blueprint or a plan.
        if (clarification is not null)
        {
            return await RequestClarificationAsync(run, clarification, cancellationToken);
        }

        if (proposed is not null)
        {
            return await PauseForReviewAsync(run, proposed, cancellationToken);
        }

        return plan is null
            ? await FailAsync(run, FailureCode.Unexpected.ToString(), NoResultMessage, cancellationToken)
            : await CompleteAsync(run, plan, cancellationToken);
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
            libraryRunId, new ProjectRef(run.ProjectId.Value, documentIds), project.DurationWeeks, run.MapParallelism, allocationPolicy, run.Scope.ToPoolScope());
        return Result.Success(workflow.StartAsync(request, cancellationToken));
    }

    private Task<Result> ApplyAsync(PlanningRun run, PlanningUpdate update, CancellationToken cancellationToken) => update switch
    {
        StageProgressed progressed => RecordProgressAsync(run, progressed, cancellationToken),
        RequirementsAnalysed analysed => SaveDigestAsync(run, analysed.Digest, cancellationToken),
        BlueprintApproved approval => SaveApprovedBlueprintAsync(run, approval.Blueprint, cancellationToken),
        RunFailed failed => FailRunAsync(run, failed, cancellationToken),
        AgentTextWritten text => PublishAgentText(run, text),
        ExternalToolCalled call => PublishExternalCall(run, call),
        StepWarning warning => RecordWarningAsync(run, ToRunStage(warning.Stage), ToRunWarningCode(warning.Code), cancellationToken),
        _ => throw new InvalidOperationException($"Unknown planning update {update.GetType().Name}."),
    };

    // A draft: shown live to the watchers and never saved.
    private Task<Result> PublishAgentText(PlanningRun run, AgentTextWritten written)
    {
        AgentTextUpdate line = written.Update;
        presenter.PublishAgentText(run.Id, new AgentTextResponse(written.Stage.ToString(), line.AgentName, line.Attempt, line.Line, line.Text));
        return Task.FromResult(Result.Success());
    }

    // A live line about an external tool call: shown to the watchers and never saved.
    private Task<Result> PublishExternalCall(PlanningRun run, ExternalToolCalled called)
    {
        presenter.PublishExternalCall(ExternalCallMappings.ToResponse(run.Id, ToRunStage(called.Stage).ToString(), called.Update));
        return Task.FromResult(Result.Success());
    }

    private async Task<Result> RecordProgressAsync(PlanningRun run, StageProgressed progressed, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        // Chunk counts belong to the analysis; the later stages only change the stage.
        Result recorded = progressed.Stage == PlanningStage.Analysing
            ? run.RecordProgress(PlanningRunStage.Analysing, progressed.Done, progressed.Total, now)
            : run.EnterStage(ToRunStage(progressed.Stage), now);

        return await SaveAndPublishAsync(run, recorded, cancellationToken);
    }

    private async Task<Result> RecordWarningAsync(PlanningRun run, PlanningRunStage stage, PlanningWarningCode code, CancellationToken cancellationToken) =>
        await SaveAndPublishAsync(run, run.RecordWarning(stage, code, timeProvider.GetUtcNow()), cancellationToken);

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

    private async Task<Result> SaveApprovedBlueprintAsync(PlanningRun run, TechBlueprint blueprint, CancellationToken cancellationToken)
    {
        // A resumed or retried run may report the approval again; the first one stays, with its time.
        StoredBlueprint? stored = await runs.FindBlueprintAsync(run.Id, cancellationToken);
        if (stored?.Approved is null)
        {
            await runs.StoreApprovedBlueprintAsync(run.Id, blueprint, timeProvider.GetUtcNow(), cancellationToken);
            await runs.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }

    private async Task<Result> RequestClarificationAsync(PlanningRun run, ClarificationRequested requested, CancellationToken cancellationToken)
    {
        // The library promises the limits; the domain checks them again, and a broken promise fails the run.
        Result<PlanningClarification> created = PlanningClarification.Create(ToDomain(requested.Reason), requested.Summary, requested.Questions);
        if (created.IsFailure)
        {
            return await FailAsync(run, FailureCode.Unexpected.ToString(), UnexpectedMessage, cancellationToken);
        }

        Result ended = run.RequestClarification(created.Value, timeProvider.GetUtcNow());
        if (ended.IsFailure)
        {
            return ended;
        }

        // Nothing is left to resume, so the run is saved and its checkpoints deleted together, as for a finished plan.
        await runs.SaveFinishedRunAsync(run.Id, cancellationToken);
        await presenter.PublishAsync(run, cancellationToken);
        return Result.Success();
    }

    private static Domain.Planning.ClarificationReason ToDomain(Agents.Abstractions.Planning.ClarificationReason reason) => reason switch
    {
        Agents.Abstractions.Planning.ClarificationReason.NotBuildable => Domain.Planning.ClarificationReason.NotBuildable,
        Agents.Abstractions.Planning.ClarificationReason.DifferentProducts => Domain.Planning.ClarificationReason.DifferentProducts,
        Agents.Abstractions.Planning.ClarificationReason.ConflictingDocuments => Domain.Planning.ClarificationReason.ConflictingDocuments,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown clarification reason."),
    };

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

    private async Task<Result> CompleteAsync(PlanningRun run, PlanProposal proposal, CancellationToken cancellationToken)
    {
        PlanContent content = riskFinder.WithPolicy(PlanContent.From(proposal));
        RiskFindings findings = riskFinder.Find(content);
        RiskReview? riskReview = null;
        if (!findings.IsEmpty)
        {
            // Only a run that is no longer running fails here, and then nothing is reviewed or saved.
            Result entered = await SaveAndPublishAsync(
                run, run.EnterStage(PlanningRunStage.ReviewingRisks, timeProvider.GetUtcNow()), cancellationToken);
            if (entered.IsFailure)
            {
                return entered;
            }

            RiskReviewResult reviewed = await ReviewRisksAsync(run, content, findings, cancellationToken);
            if (reviewed.ExternalToolsUnavailable)
            {
                Result warned = await RecordWarningAsync(
                    run, PlanningRunStage.ReviewingRisks, PlanningWarningCode.ExternalToolsUnavailable, cancellationToken);
                if (warned.IsFailure)
                {
                    return warned;
                }
            }

            riskReview = reviewed.Outcome == RiskReviewOutcome.Completed ? reviewed.Review : null;
        }

        // A task-hours edit of the project's previous plan can take the same number at the same moment. The save
        // then reports it, and the number is worked out again, once; after that the run fails.
        PlanningRun current = run;
        for (int attempt = 0; attempt <= MaxPlanNumberRetries; attempt++)
        {
            Result completed = current.CompletePlan(timeProvider.GetUtcNow());
            if (completed.IsFailure)
            {
                return completed;
            }

            int number = await plans.NextNumberAsync(current.ProjectId, cancellationToken);
            plans.Add(PlanVersion.CreateFirst(current.OwnerId, current.ProjectId, current.Id, number, timeProvider.GetUtcNow()), content, riskReview);

            // The run, its first plan version and the deletion of its checkpoints are saved together.
            if (await runs.SaveFinishedRunAsync(current.Id, cancellationToken))
            {
                await presenter.PublishAsync(current, cancellationToken);
                return Result.Success();
            }

            PlanningLog.PlanNumberTaken(logger, current.Id.Value, number);
            current = await runs.FindAsync(current.Id, cancellationToken)
                ?? throw new InvalidOperationException($"Planning run {current.Id.Value} disappeared while its plan was being saved.");
        }

        return await FailAsync(current, FailureCode.Unexpected.ToString(), PlanNumberTakenMessage, cancellationToken);
    }

    // The review only explains what C# found, so the plan is saved whatever the reviewer does; cancellation still propagates.
    private async Task<RiskReviewResult> ReviewRisksAsync(PlanningRun run, PlanContent content, RiskFindings findings, CancellationToken cancellationToken)
    {
        var textSink = new PlanningRunTextSink(presenter, run.Id, PlanningRunStage.ReviewingRisks);
        var callSink = new PlanningRunCallSink(presenter, run.Id, PlanningRunStage.ReviewingRisks);
        RiskReviewResult result = await riskReviewer.ReviewAsync(PlanRiskFinder.ReviewRequestFor(content, findings), textSink, callSink, cancellationToken);
        if (result.Outcome != RiskReviewOutcome.Completed)
        {
            PlanningLog.RiskReviewSkipped(logger, run.Id.Value, result.Outcome.ToString());
        }

        return result;
    }

    private Task<Result> FailRunAsync(PlanningRun run, RunFailed failed, CancellationToken cancellationToken)
    {
        PlanningLog.RunFailed(logger, run.Id.Value, failed.Code.ToString());
        PlanningLog.RunFailedMessage(logger, run.Id.Value, failed.Message);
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

    private static PlanningWarningCode ToRunWarningCode(WarningCode code) => code switch
    {
        WarningCode.ExternalToolsUnavailable => PlanningWarningCode.ExternalToolsUnavailable,
        WarningCode.IntakeCheckInconclusive => PlanningWarningCode.IntakeCheckInconclusive,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown warning code."),
    };

    private static PlanningRunStage ToRunStage(PlanningStage stage) => stage switch
    {
        PlanningStage.CheckingScope => PlanningRunStage.CheckingScope,
        PlanningStage.Analysing => PlanningRunStage.Analysing,
        PlanningStage.DesigningBlueprint => PlanningRunStage.DesigningBlueprint,
        PlanningStage.ApplyingDecision => PlanningRunStage.ApplyingDecision,
        PlanningStage.DecomposingTasks => PlanningRunStage.DecomposingTasks,
        PlanningStage.AllocatingCapacity => PlanningRunStage.AllocatingCapacity,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown planning stage."),
    };
}

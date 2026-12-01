namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>
/// The planning workflow as the host sees it. The library runs the steps and reports what happens as
/// <see cref="PlanningUpdate"/> records; no workflow-framework type crosses this boundary.
/// </summary>
/// <remarks>
/// A run reads its documents through <see cref="IRequirementsDocumentSource"/> and saves its progress
/// through <see cref="IPlanningCheckpointStore"/>. Expected problems (no model configured, chunks that
/// could not be analysed, a checkpoint from another topology) are reported as <see cref="RunFailed"/>,
/// not thrown.
/// </remarks>
public interface IPlanningWorkflow
{
    /// <summary>Starts a new run and streams its updates until the run completes or fails.</summary>
    /// <param name="request">The run to start.</param>
    /// <param name="cancellationToken">Cancels the run. Its checkpoints stay, so it can resume.</param>
    /// <returns>The updates, in order.</returns>
    IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken);

    /// <summary>
    /// Continues a run that was interrupted (for example by a restart) from its latest checkpoint and
    /// streams the remaining updates.
    /// </summary>
    /// <param name="request">The run to resume, with the parallelism it started with.</param>
    /// <param name="cancellationToken">Cancels the run. Its checkpoints stay, so it can resume again.</param>
    /// <returns>The updates, in order.</returns>
    IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, CancellationToken cancellationToken);

    /// <summary>
    /// Continues a run that waits for the blueprint review: answers the pending review with the user's decision,
    /// applies it, and streams the remaining updates (<see cref="StageProgressed"/> for
    /// <see cref="PlanningStage.ApplyingDecision"/>, then <see cref="BlueprintApproved"/>).
    /// </summary>
    /// <param name="request">The run to resume, with the parallelism it started with.</param>
    /// <param name="decision">The approval, with any swaps. A swap that cannot apply ends the run as <see cref="FailureCode.BlueprintInvalid"/>.</param>
    /// <param name="cancellationToken">Cancels the run. Its checkpoints stay, so it can resume again.</param>
    /// <returns>The updates, in order.</returns>
    IAsyncEnumerable<PlanningUpdate> ResumeWithBlueprintDecisionAsync(ResumePlanning request, BlueprintDecision decision, CancellationToken cancellationToken);

    /// <summary>
    /// Retries a run that failed, from its latest checkpoint. Only the failed step runs again: the failed chunks, or
    /// the Solution Architect. A checkpoint of another workflow shape ends as <see cref="FailureCode.CheckpointNotResumable"/>.
    /// </summary>
    /// <param name="request">The run to retry, with the parallelism it started with.</param>
    /// <param name="cancellationToken">Cancels the run. Its checkpoints stay, so it can resume again.</param>
    /// <returns>The updates, in order.</returns>
    IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(ResumePlanning request, CancellationToken cancellationToken);

    /// <summary>
    /// The version of the workflow's shape (its steps and the links between them). The host stores it with
    /// each run; a checkpoint resumes only on the same version.
    /// </summary>
    int TopologyVersion { get; }
}

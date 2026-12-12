using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;

using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Application.Contracts.Repositories.Planning;

/// <summary>
/// Port: where planning runs, their results and their checkpoints are stored. Only the current
/// owner's data is visible, so another owner's run is simply not found.
/// </summary>
public interface IPlanningRunRepository
{
    /// <summary>The tracked run, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<PlanningRun?> FindAsync(PlanningRunId id, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets every unsaved change and reads the run again as it was last saved, tracked. For recovering after a
    /// failed save, when the run object in memory is ahead of the stored one. <see langword="null"/> when it is gone.
    /// </summary>
    Task<PlanningRun?> ReloadAsync(PlanningRunId id, CancellationToken cancellationToken);

    /// <summary>The project's newest run, or <see langword="null"/> when it has none.</summary>
    Task<PlanningRun?> FindLatestAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>The scope of each of these runs, as it was when the run started. A run that does not exist (or is another owner's) is missing from the result. Not tracked.</summary>
    Task<IReadOnlyDictionary<PlanningRunId, PlanningScope>> FindScopesAsync(
        IReadOnlyCollection<PlanningRunId> runIds, CancellationToken cancellationToken);

    /// <summary>Whether the project has a run that is still running.</summary>
    Task<bool> HasRunningRunAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>Whether the run has at least one saved checkpoint.</summary>
    Task<bool> HasCheckpointAsync(PlanningRunId runId, CancellationToken cancellationToken);

    void Add(PlanningRun run);

    /// <summary>Adds the result of the analysis. It is saved by the next save, together with the run's status.</summary>
    void AddDigest(PlanningRunId runId, RequirementsDigest digest);

    /// <summary>The result of the analysis, or <see langword="null"/> when the run has not produced one.</summary>
    Task<RequirementsDigest?> FindDigestAsync(PlanningRunId runId, CancellationToken cancellationToken);

    /// <summary>The run's blueprint, or <see langword="null"/> when none was proposed yet.</summary>
    Task<StoredBlueprint?> FindBlueprintAsync(PlanningRunId runId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the proposed blueprint, replacing an earlier one (a restart after the user decided proposes again).
    /// It is saved by the next save, together with the run's status.
    /// </summary>
    Task StoreProposedBlueprintAsync(PlanningRunId runId, TechBlueprint blueprint, CancellationToken cancellationToken);

    /// <summary>Stores the approved blueprint of a run that has a proposed one. It is saved by the next save.</summary>
    Task StoreApprovedBlueprintAsync(
        PlanningRunId runId, TechBlueprint blueprint, DateTimeOffset approvedAt, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the pending changes (the finished run and its plan version, if it has one) and deletes every checkpoint of the run,
    /// in one transaction, so a crash cannot leave a finished run with a checkpoint. A run without
    /// checkpoints is fine. Returns <see langword="false"/> when another plan version took the number of the one
    /// added; nothing is saved then, and the added version and the run object are forgotten:
    /// the caller loads the run again with <see cref="FindAsync"/> (still running) and finishes it with a new number.
    /// Other failures propagate.
    /// </summary>
    Task<bool> SaveFinishedRunAsync(PlanningRunId runId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves a run that was just added or just made running. Returns <see langword="false"/> when another running
    /// run of the same project won the race (the one-running-run-per-project rule); other failures propagate.
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

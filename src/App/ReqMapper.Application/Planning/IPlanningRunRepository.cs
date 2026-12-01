using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Application.Planning;

/// <summary>
/// Port: where planning runs, their results and their checkpoints are stored. Only the current
/// owner's data is visible, so another owner's run is simply not found.
/// </summary>
public interface IPlanningRunRepository
{
    /// <summary>The tracked run, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<PlanningRun?> FindAsync(PlanningRunId id, CancellationToken cancellationToken);

    /// <summary>Whether the project has a run that is still running.</summary>
    Task<bool> HasRunningRunAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>Whether the run has at least one saved checkpoint.</summary>
    Task<bool> HasCheckpointAsync(PlanningRunId runId, CancellationToken cancellationToken);

    void Add(PlanningRun run);

    /// <summary>Adds the result of a run. It is saved by the next <see cref="SaveChangesAsync"/>, together with the run's status.</summary>
    void AddDigest(PlanningRunId runId, RequirementsDigest digest);

    /// <summary>The result of a completed run, or <see langword="null"/> when it has none.</summary>
    Task<RequirementsDigest?> FindDigestAsync(PlanningRunId runId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the pending changes (the completed run and its digest) and deletes every checkpoint of the run,
    /// in one transaction, so a crash cannot leave a completed run with a checkpoint. A run without
    /// checkpoints is fine.
    /// </summary>
    Task SaveCompletedRunAsync(PlanningRunId runId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves a run that was just added. Returns <see langword="false"/> when another running run of the
    /// same project won the race (the one-running-run-per-project rule); other failures propagate.
    /// </summary>
    Task<bool> TrySaveNewRunAsync(CancellationToken cancellationToken);
}

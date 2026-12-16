using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Helpers.Projects;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

/// <summary>
/// Starts planning for a project: the run records the documents that are ready now, so a document
/// uploaded later is not part of it. The run also records the scope the user picked (the teams, or best technology), which is fixed for the run. A project can have one running run at a time. The run is saved
/// before its job is queued, so a job never refers to a run that does not exist; if the host stops
/// before the job is picked up, startup recovery queues it again (ADR 0026).
/// </summary>
public sealed class StartPlanningRunHandler(
    IProjectRepository projects,
    IRequirementsDocumentRepository documents,
    IPlanningRunRepository runs,
    IPlanningJobScheduler scheduler,
    IPlanningWorkflow workflow,
    PlanningRunPresenter presenter,
    PlanningScopeResolver scopeResolver,
    PlanningRunSettings settings,
    TimeProvider timeProvider)
{
    public async Task<Result<StartPlanningRunResponse>> HandleAsync(
        StartPlanningRunCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Project> found = await projects.FindAsync(command.ProjectId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<StartPlanningRunResponse>(found.Errors);
        }

        Project project = found.Value;
        if (await runs.HasRunningRunAsync(project.Id, cancellationToken))
        {
            return Result.Failure<StartPlanningRunResponse>(PlanningRunErrors.RunAlreadyActive);
        }

        Result<PlanningScope> scope = await scopeResolver.ResolveAsync(command.Request, cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<StartPlanningRunResponse>(scope.Errors);
        }

        IReadOnlyList<DocumentId> readyDocuments = await ListReadyDocumentsAsync(project.Id, cancellationToken);

        Result<PlanningRun> started = PlanningRun.Start(
            project.OwnerId,
            project.Id,
            readyDocuments,
            settings.MapParallelism,
            workflow.TopologyVersion,
            timeProvider.GetUtcNow(),
            scope.Value);
        if (started.IsFailure)
        {
            return Result.Failure<StartPlanningRunResponse>(started.Errors);
        }

        PlanningRun run = started.Value;
        runs.Add(run);
        if (!await runs.TrySaveChangesAsync(cancellationToken))
        {
            return Result.Failure<StartPlanningRunResponse>(PlanningRunErrors.RunAlreadyActive);
        }

        await presenter.PublishAsync(run, cancellationToken);
        await scheduler.ScheduleAsync(new PlanningJob(run.Id, run.OwnerId, PlanningJobKind.Start), cancellationToken);

        return Result.Success(new StartPlanningRunResponse(run.Id.Value));
    }

    private async Task<IReadOnlyList<DocumentId>> ListReadyDocumentsAsync(ProjectId projectId, CancellationToken cancellationToken)
    {
        IReadOnlyList<RequirementsDocument> all = await documents.ListForProjectAsync(projectId, cancellationToken);

        return [.. all.Where(document => document.Status == DocumentStatus.Ready).Select(document => document.Id)];
    }
}

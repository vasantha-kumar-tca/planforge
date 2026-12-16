using PlanForge.Domain.Documents;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;

namespace PlanForge.Application.Tests.TestData;

/// <summary>Builds planning runs through the real domain method.</summary>
internal static class PlanningRunBuilder
{
    public const int TopologyVersion = 1;
    public const int MapParallelism = 3;

    public static PlanningRun Running(ProjectId? projectId = null, int topologyVersion = TopologyVersion, PlanningScope? scope = null) =>
        PlanningRun.Start(
            ProjectBuilder.Owner,
            projectId ?? ProjectId.New(),
            [DocumentId.New(), DocumentId.New()],
            MapParallelism,
            topologyVersion,
            ProjectBuilder.Now,
            scope).Value;

    public static PlanningRun Approved(ProjectId? projectId = null)
    {
        PlanningRun run = Running(projectId);
        run.CompletePlan(ProjectBuilder.Now);
        return run;
    }

    public static PlanningRun AwaitingReview(ProjectId? projectId = null, PlanningScope? scope = null)
    {
        PlanningRun run = Running(projectId, scope: scope);
        run.AwaitBlueprintReview(ProjectBuilder.Now);
        return run;
    }

    public static PlanningRun Failed(ProjectId? projectId = null, string code = "ChunksNotAnalysed")
    {
        PlanningRun run = Running(projectId);
        run.Fail(code, "message", ProjectBuilder.Now);
        return run;
    }

    public static PlanningRun NeedingClarification(ProjectId? projectId = null)
    {
        PlanningRun run = Running(projectId);
        run.RequestClarification(PlanningClarification.Create(ClarificationReason.NotBuildable, "A story.", ["Which system should be built?", "Who will use it?"]).Value, ProjectBuilder.Now);
        return run;
    }
}

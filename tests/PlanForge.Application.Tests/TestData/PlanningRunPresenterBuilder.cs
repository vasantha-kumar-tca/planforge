using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Helpers.Planning;

namespace PlanForge.Application.Tests.TestData;

/// <summary>Builds the presenter the planning handlers share, over a workflow whose topology version a test can choose.</summary>
internal static class PlanningRunPresenterBuilder
{
    public static PlanningRunPresenter Create(
        IPlanningRunRepository runs,
        IPlanningProgressPublisher? publisher = null,
        int topologyVersion = PlanningRunBuilder.TopologyVersion)
    {
        IPlanningWorkflow workflow = Substitute.For<IPlanningWorkflow>();
        workflow.TopologyVersion.Returns(topologyVersion);
        return new PlanningRunPresenter(runs, workflow, publisher ?? new RecordingPlanningProgressPublisher());
    }
}

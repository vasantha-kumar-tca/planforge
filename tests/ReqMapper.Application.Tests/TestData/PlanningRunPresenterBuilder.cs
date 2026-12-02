using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Application.Helpers.Planning;

namespace ReqMapper.Application.Tests.TestData;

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

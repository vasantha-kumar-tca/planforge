using ReqMapper.Application.Planning;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>A progress publisher that keeps what it was given, so a test can check what watchers would see.</summary>
internal sealed class RecordingPlanningProgressPublisher : IPlanningProgressPublisher
{
    public List<PlanningRunResponse> Published { get; } = [];

    public void Publish(PlanningRunResponse run) => Published.Add(run);
}

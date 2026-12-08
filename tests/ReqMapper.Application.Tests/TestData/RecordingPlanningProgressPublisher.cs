using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>A progress publisher that keeps what it was given, so a test can check what watchers would see.</summary>
internal sealed class RecordingPlanningProgressPublisher : IPlanningProgressPublisher
{
    public List<PlanningRunResponse> Published { get; } = [];

    public List<(PlanningRunId RunId, AgentTextResponse Text)> Texts { get; } = [];

    public List<ExternalCallResponse> Calls { get; } = [];

    public void Publish(PlanningRunResponse run) => Published.Add(run);

    public void PublishAgentText(PlanningRunId id, AgentTextResponse text) => Texts.Add((id, text));

    public void PublishExternalCall(ExternalCallResponse externalCall) => Calls.Add(externalCall);
}

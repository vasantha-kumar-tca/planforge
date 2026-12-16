using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.Workflow;

namespace PlanForge.Agents.Tests.Workflow;

public sealed class PlanningEventMapperTests
{
    private static readonly ExternalToolCallUpdate _update =
        new("SolutionArchitect", "MicrosoftLearn", "docs_search", 2, ExternalCallStatus.Done, null, "azure hosting");

    [Fact]
    public void An_external_call_event_becomes_an_external_tool_called_update_with_its_stage_and_call()
    {
        PlanningUpdate? mapped = PlanningEventMapper.Map(new PlanningExternalCallEvent(PlanningStage.DesigningBlueprint, _update));

        ExternalToolCalled called = mapped.ShouldBeOfType<ExternalToolCalled>();
        called.Stage.ShouldBe(PlanningStage.DesigningBlueprint);
        called.Update.ShouldBe(_update);
    }
}

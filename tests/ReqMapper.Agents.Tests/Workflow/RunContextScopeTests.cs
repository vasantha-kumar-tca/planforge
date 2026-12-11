using System.Text.Json;
using System.Text.Json.Nodes;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Tests.TestData;
using ReqMapper.Agents.Tests.TestDoubles;
using ReqMapper.Agents.Workflow;

namespace ReqMapper.Agents.Tests.Workflow;

public sealed class RunContextScopeTests
{
    [Fact]
    public void A_checkpoint_written_before_scopes_existed_reads_as_the_entire_pool()
    {
        RunContext context = new(InMemoryDocumentSource.Project, 12, 2, AllocationBuilder.Policy, new PlanningPoolScope([AllocationBuilder.Id(1)], BlueprintStrategy.BestTechnicalFit));
        JsonObject node = JsonNode.Parse(JsonSerializer.Serialize(context, PlanningJsonContext.CheckpointOptions)).ShouldBeOfType<JsonObject>();
        node.Remove("Scope").ShouldBeTrue();

        RunContext old = node.Deserialize<RunContext>(PlanningJsonContext.CheckpointOptions).ShouldNotBeNull();

        old.EffectiveScope.MemberIds.ShouldBeNull();
        old.EffectiveScope.Strategy.ShouldBe(BlueprintStrategy.PreferPoolSkills);
    }

    [Fact]
    public void A_scope_survives_the_checkpoint()
    {
        PlanningPoolScope scope = new([AllocationBuilder.Id(1), AllocationBuilder.Id(2)], BlueprintStrategy.PreferPoolSkills);
        RunContext context = new(InMemoryDocumentSource.Project, 12, 2, AllocationBuilder.Policy, scope);

        RunContext read = JsonSerializer.Deserialize<RunContext>(JsonSerializer.Serialize(context, PlanningJsonContext.CheckpointOptions), PlanningJsonContext.CheckpointOptions).ShouldNotBeNull();

        read.EffectiveScope.MemberIds.ShouldBe(scope.MemberIds);
    }
}

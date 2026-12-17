using System.Text.Json;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Workflow;

namespace PlanForge.Agents.Tests.Contracts;

public sealed class BlueprintContextJsonTests
{
    [Fact]
    public void A_blueprint_with_context_survives_a_checkpoint_round_trip()
    {
        var location = new SourceLocation(Guid.Parse("22222222-2222-2222-2222-222222222222"), "brief.pdf", null, 1, 2, 1, null);
        var evidence = new Evidence(new EvidenceId(1), "Customers place orders.", location);
        TechChoice choice = new TechChoice("Backend", "ASP.NET Core", "C#", "csharp", OriginTag.Mandated, 2, false, "Required.", [evidence], null)
        {
            Kind = ContainerKind.Api,
            Responsibility = "Order rules",
        };
        var context = new SystemContext(
            [new ContextPerson("Customer", "Places orders", [evidence])],
            [new ExternalSystem("Payment gateway", "Takes payments", [evidence])],
            [new Relationship(new DiagramElementRef(DiagramElementKind.Person, "Customer"), new DiagramElementRef(DiagramElementKind.Container, "Backend"), "Places orders")])
        {
            Flows =
            [
                new SequenceFlow(
                    "Customer orders",
                    new DiagramElementRef(DiagramElementKind.Person, "Customer"),
                    [new FlowStep(1, new DiagramElementRef(DiagramElementKind.Person, "Customer"), new DiagramElementRef(DiagramElementKind.Container, "Backend"), "Order", FlowStepKind.Call)],
                    [evidence]),
            ],
        };
        var blueprint = new TechBlueprint([choice]) { Context = context };

        string json = JsonSerializer.Serialize(blueprint, PlanningJsonContext.CheckpointOptions);
        TechBlueprint? back = JsonSerializer.Deserialize<TechBlueprint>(json, PlanningJsonContext.CheckpointOptions);

        back.ShouldNotBeNull();
        back.Choices.ShouldHaveSingleItem().Kind.ShouldBe(ContainerKind.Api);
        back.Choices[0].Responsibility.ShouldBe("Order rules");
        back.Context.ShouldNotBeNull().People.ShouldHaveSingleItem().Name.ShouldBe("Customer");
        back.Context.ExternalSystems.ShouldHaveSingleItem().Name.ShouldBe("Payment gateway");
        back.Context.Relationships.ShouldHaveSingleItem().To.Kind.ShouldBe(DiagramElementKind.Container);
        SequenceFlow flow = back.Context.Flows.ShouldNotBeNull().ShouldHaveSingleItem();
        flow.Steps.ShouldHaveSingleItem().Kind.ShouldBe(FlowStepKind.Call);
        flow.Evidence.ShouldHaveSingleItem().Quote.ShouldBe("Customers place orders.");
    }

    [Theory]
    [InlineData(ContainerKind.Cache)]
    [InlineData(ContainerKind.Identity)]
    public void The_new_container_kinds_survive_a_checkpoint_round_trip(ContainerKind kind)
    {
        TechChoice choice = new TechChoice("Layer", "Tech", "Skill", "skill", OriginTag.Preferred, 1, false, "Why.", [], null) { Kind = kind };

        string json = JsonSerializer.Serialize(new TechBlueprint([choice]), PlanningJsonContext.CheckpointOptions);
        TechBlueprint? back = JsonSerializer.Deserialize<TechBlueprint>(json, PlanningJsonContext.CheckpointOptions);

        back.ShouldNotBeNull().Choices.ShouldHaveSingleItem().Kind.ShouldBe(kind);
    }
}

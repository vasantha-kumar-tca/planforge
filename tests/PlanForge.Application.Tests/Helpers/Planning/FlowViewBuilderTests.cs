using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Tests.Helpers.Planning;

public sealed class FlowViewBuilderTests
{
    private static TechChoice Choice(string layer, ContainerKind kind) =>
        new(layer, $"{layer} tech", "Skill", "skill", OriginTag.PoolAligned, 1, false, "Why.", [], Replaces: null) { Kind = kind };

    private static Evidence Quote() =>
        new(new EvidenceId(1), "Customers place orders.", new SourceLocation(Guid.Empty, "spec.pdf", null, 1, 1, 2, null));

    private static DiagramElementRef Person(string name) => new(DiagramElementKind.Person, name);

    private static DiagramElementRef Container(string layer) => new(DiagramElementKind.Container, layer);

    private static DiagramElementRef External(string name) => new(DiagramElementKind.ExternalSystem, name);

    private static FlowStep Step(int number, DiagramElementRef from, DiagramElementRef to, FlowStepKind kind = FlowStepKind.Call) =>
        new(number, from, to, $"Step {number}", kind);

    private static TechBlueprint Blueprint(IReadOnlyList<SequenceFlow>? flows) =>
        new([Choice("Web app", ContainerKind.WebApp), Choice("Backend", ContainerKind.Api), Choice("Database", ContainerKind.Database)])
        {
            Context = new SystemContext(
                [new ContextPerson("Customer", "Orders", [Quote()])],
                [new ExternalSystem("Payment gateway", "Takes payments", [Quote()])],
                []) { Flows = flows },
        };

    private static SequenceFlow Order(params FlowStep[] steps) =>
        new("Customer places an order", Person("Customer"), steps, [Quote()]);

    [Fact]
    public void A_blueprint_without_context_was_made_before_flows()
    {
        FlowsViewResponse view = FlowViewBuilder.Build(new TechBlueprint([Choice("Backend", ContainerKind.Api)]));

        view.MadeBeforeFlows.ShouldBeTrue();
        view.Items.ShouldBeEmpty();
    }

    [Fact]
    public void A_context_without_flows_was_made_before_flows()
    {
        FlowsViewResponse view = FlowViewBuilder.Build(Blueprint(null));

        view.MadeBeforeFlows.ShouldBeTrue();
    }

    [Fact]
    public void A_run_that_found_no_flows_is_empty_but_not_old()
    {
        FlowsViewResponse view = FlowViewBuilder.Build(Blueprint([]));

        view.MadeBeforeFlows.ShouldBeFalse();
        view.Items.ShouldBeEmpty();
    }

    [Fact]
    public void Participants_run_person_then_containers_then_externals_and_steps_index_into_them()
    {
        SequenceFlow flow = Order(
            Step(1, Person("Customer"), Container("Web app")),
            Step(2, Container("Web app"), Container("Backend")),
            Step(3, Container("Backend"), External("Payment gateway")),
            Step(4, External("Payment gateway"), Container("Backend"), FlowStepKind.Reply));

        FlowViewResponse item = FlowViewBuilder.Build(Blueprint([flow])).Items.ShouldHaveSingleItem();

        item.Participants.Select(participant => participant.Name).ShouldBe(["Customer", "Web app", "Backend", "Payment gateway"]);
        item.Participants.Select(participant => participant.Type).ShouldBe(["Person", "Container", "Container", "ExternalSystem"]);
        item.Steps.Select(step => (step.Number, step.From, step.To, step.Kind)).ShouldBe(
        [
            (1, 0, 1, "Call"),
            (2, 1, 2, "Call"),
            (3, 2, 3, "Call"),
            (4, 3, 2, "Reply"),
        ]);
        item.Evidence.ShouldHaveSingleItem();
    }

    [Fact]
    public void A_container_participant_carries_its_layer_and_kind()
    {
        FlowViewResponse item = FlowViewBuilder.Build(Blueprint([Order(Step(1, Person("Customer"), Container("Backend"))) ])).Items.Single();

        FlowParticipantResponse backend = item.Participants.Single(participant => participant.Type == "Container");
        backend.Layer.ShouldBe("Backend");
        backend.ContainerKind.ShouldBe("Api");
    }

    [Fact]
    public void An_external_actor_goes_first_among_the_external_systems()
    {
        SequenceFlow flow = new(
            "Gateway confirms payment",
            External("Payment gateway"),
            [Step(1, External("Payment gateway"), Container("Backend"))],
            [Quote()]);

        FlowViewBuilder.Build(Blueprint([flow])).Items.Single().Participants.Select(participant => participant.Name)
            .ShouldBe(["Backend", "Payment gateway"]);
    }

    [Fact]
    public void A_step_whose_end_is_no_longer_shown_is_skipped_and_the_rest_renumbered()
    {
        SequenceFlow flow = Order(
            Step(1, Person("Customer"), Container("Web app")),
            Step(2, Container("Web app"), Container("Removed layer")),
            Step(3, Container("Web app"), Container("Backend")));

        FlowViewResponse item = FlowViewBuilder.Build(Blueprint([flow])).Items.Single();

        item.Steps.Select(step => step.Number).ShouldBe([1, 2]);
        item.Steps.Select(step => step.Label).ShouldBe(["Step 1", "Step 3"]);
    }

    [Fact]
    public void A_flow_with_no_step_left_is_left_out()
    {
        SequenceFlow flow = Order(Step(1, Container("Gone"), Container("Also gone")));

        FlowViewBuilder.Build(Blueprint([flow])).Items.ShouldBeEmpty();
    }

    [Fact]
    public void A_missing_blueprint_is_rejected() =>
        Should.Throw<ArgumentNullException>(() => FlowViewBuilder.Build(null!));
}

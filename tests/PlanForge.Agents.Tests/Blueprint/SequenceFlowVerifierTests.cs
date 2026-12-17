using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Tests.TestData;

namespace PlanForge.Agents.Tests.Blueprint;

public sealed class SequenceFlowVerifierTests
{
    private const string Quote = "Customers place orders and the Payment gateway takes the money.";

    private static readonly RequirementsDigest _digest = DigestBuilder.WithQuote(Quote);

    private static readonly IReadOnlyList<TechChoice> _choices = [Choice("Frontend"), Choice("Backend"), Choice("Database")];

    private static readonly SystemContext _context = new(
        [new ContextPerson("Customers", "Buys.", [])],
        [new ExternalSystem("Payment gateway", "Takes payments.", [])],
        []);

    private static TechChoice Choice(string layer) =>
        new(layer, "Tech", "Skill", "skill", OriginTag.PoolAligned, 1, false, "Why.", [], Replaces: null);

    private static ProposedFlowStep Step(string from, string to, string label = "Does it", string kind = "Call") =>
        new(KindOf(from), from, KindOf(to), to, label, kind);

    private static string KindOf(string name) => name switch
    {
        "Customers" => "Person",
        "Payment gateway" => "ExternalSystem",
        _ => "Container",
    };

    private static ProposedFlow Flow(string name = "Customer places an order", string actor = "Customers", int[]? evidence = null, params ProposedFlowStep[] steps) =>
        new(name, KindOf(actor), actor, evidence ?? [1], steps.Length > 0 ? steps : [Step("Customers", "Frontend"), Step("Frontend", "Backend")]);

    private static IReadOnlyList<SequenceFlow> Verify(params ProposedFlow[] flows) =>
        SequenceFlowVerifier.Verify(flows, _context, _choices, _digest);

    [Fact]
    public void A_valid_flow_is_kept_with_its_quote_and_steps_numbered_from_one()
    {
        SequenceFlow flow = Verify(Flow(steps: [Step("Customers", "Frontend", "Submit order"), Step("Frontend", "Backend", "Send order"), Step("Backend", "Database", "Save order")]))
            .ShouldHaveSingleItem();

        flow.Name.ShouldBe("Customer places an order");
        flow.Actor.ShouldBe(new DiagramElementRef(DiagramElementKind.Person, "Customers"));
        flow.Evidence.ShouldHaveSingleItem().Quote.ShouldBe(Quote);
        flow.Steps.Select(step => step.Number).ShouldBe([1, 2, 3]);
        flow.Steps[0].ShouldBe(new FlowStep(1, new DiagramElementRef(DiagramElementKind.Person, "Customers"), new DiagramElementRef(DiagramElementKind.Container, "Frontend"), "Submit order", FlowStepKind.Call));
    }

    [Fact]
    public void A_step_to_a_part_that_does_not_exist_is_dropped_and_the_rest_is_renumbered()
    {
        SequenceFlow flow = Verify(Flow(steps: [Step("Customers", "Frontend"), Step("Backend", "Warehouse robot"), Step("Frontend", "Backend")])).ShouldHaveSingleItem();

        flow.Steps.Select(step => (step.Number, step.To.Name)).ShouldBe([(1, "Frontend"), (2, "Backend")]);
    }

    [Fact]
    public void A_flow_whose_evidence_does_not_resolve_or_does_not_name_the_actor_is_dropped()
    {
        Verify(Flow(evidence: [99])).ShouldBeEmpty();
        Verify(Flow(actor: "Payment gateway", evidence: [99], steps: [Step("Payment gateway", "Backend"), Step("Backend", "Payment gateway")])).ShouldBeEmpty();
        SequenceFlowVerifier.Verify([Flow()], _context, _choices, DigestBuilder.WithQuote("Nobody is named here.")).ShouldBeEmpty();
    }

    [Fact]
    public void A_flow_whose_actor_is_not_a_kept_person_or_external_system_is_dropped()
    {
        Verify(Flow(actor: "Frontend", steps: [Step("Frontend", "Backend"), Step("Backend", "Frontend", "Reply", "Reply")])).ShouldBeEmpty();
        Verify(Flow(actor: "Stranger")).ShouldBeEmpty();
    }

    [Fact]
    public void An_external_system_can_be_the_actor_when_the_quote_names_it()
    {
        Verify(Flow("Gateway confirms payment", "Payment gateway", steps: [Step("Payment gateway", "Backend", "Confirm"), Step("Backend", "Database", "Save")]))
            .ShouldHaveSingleItem().Actor.Kind.ShouldBe(DiagramElementKind.ExternalSystem);
    }

    [Fact]
    public void A_flow_with_fewer_than_two_kept_steps_or_no_step_touching_the_actor_is_dropped()
    {
        Verify(Flow(steps: [Step("Customers", "Frontend")])).ShouldBeEmpty();
        Verify(Flow(steps: [Step("Customers", "Nowhere"), Step("Frontend", "Backend")])).ShouldBeEmpty();
        Verify(Flow(steps: [Step("Frontend", "Backend"), Step("Backend", "Database")])).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Teleport")]
    [InlineData("")]
    public void A_step_with_an_unknown_kind_is_dropped(string kind)
    {
        Verify(Flow(steps: [Step("Customers", "Frontend", kind: kind), Step("Frontend", "Backend")])).ShouldBeEmpty();
    }

    [Fact]
    public void Equal_ends_become_a_self_step_and_a_self_step_with_two_ends_is_dropped()
    {
        SequenceFlow flow = Verify(Flow(steps:
        [
            Step("Customers", "Frontend"),
            Step("Backend", "Backend", "Check stock", "Call"),
            Step("Frontend", "Backend", "Not a self step", "Self"),
            Step("Backend", "Database", "Save"),
        ])).ShouldHaveSingleItem();

        flow.Steps.Select(step => (step.Label, step.Kind)).ShouldBe([("Does it", FlowStepKind.Call), ("Check stock", FlowStepKind.Self), ("Save", FlowStepKind.Call)]);
    }

    [Fact]
    public void A_label_that_is_empty_or_too_long_drops_the_step()
    {
        string tooLong = new('x', SystemContextVerifier.MaxLabelLength + 1);
        string longest = new('y', SystemContextVerifier.MaxLabelLength);

        SequenceFlow flow = Verify(Flow(steps: [Step("Customers", "Frontend", " "), Step("Customers", "Frontend", tooLong), Step("Customers", "Frontend", longest), Step("Frontend", "Backend")]))
            .ShouldHaveSingleItem();

        flow.Steps.Count.ShouldBe(2);
        flow.Steps[0].Label.ShouldBe(longest);
    }

    [Fact]
    public void A_flow_name_must_be_unique_and_within_its_length_limits()
    {
        Verify(Flow("ab"), Flow(new string('n', SequenceFlowVerifier.MaxFlowNameLength + 1)), Flow(" "))
            .ShouldBeEmpty();
        Verify(Flow("Same name"), Flow("same NAME")).ShouldHaveSingleItem();
        Verify(Flow("abc"), Flow(new string('m', SequenceFlowVerifier.MaxFlowNameLength))).Count.ShouldBe(2);
    }

    [Fact]
    public void Flows_and_steps_beyond_the_caps_are_dropped_in_proposal_order()
    {
        ProposedFlowStep[] many = [.. Enumerable.Range(1, SequenceFlowVerifier.MaxStepsPerFlow + 5).Select(number => Step("Customers", "Frontend", $"Step {number}"))];
        ProposedFlow[] flows = [.. Enumerable.Range(1, SequenceFlowVerifier.MaxFlows + 3).Select(number => Flow($"Journey {number}", steps: many))];

        IReadOnlyList<SequenceFlow> kept = Verify(flows);

        kept.Count.ShouldBe(SequenceFlowVerifier.MaxFlows);
        kept[0].Name.ShouldBe("Journey 1");
        kept[0].Steps.Count.ShouldBe(SequenceFlowVerifier.MaxStepsPerFlow);
        kept[0].Steps[^1].Label.ShouldBe($"Step {SequenceFlowVerifier.MaxStepsPerFlow}");
    }

    [Fact]
    public void Null_items_and_null_lists_are_tolerated()
    {
        ProposedFlow?[] flows = [null, new ProposedFlow("Journey", "Person", "Customers", null!, null!), Flow()];

        SequenceFlowVerifier.Verify(flows!, _context, _choices, _digest).ShouldHaveSingleItem().Name.ShouldBe("Customer places an order");
    }

    [Fact]
    public void Keeping_flows_consistent_drops_steps_of_a_removed_layer_and_renumbers()
    {
        SequenceFlow flow = Verify(Flow(steps: [Step("Customers", "Frontend"), Step("Frontend", "Backend"), Step("Backend", "Database")])).ShouldHaveSingleItem();
        TechChoice[] withoutBackend = [Choice("Frontend"), Choice("Database")];

        IReadOnlyList<SequenceFlow> kept = SequenceFlowVerifier.KeepConsistent([flow], _context, withoutBackend);

        kept.ShouldBeEmpty();
        SequenceFlow longer = Verify(Flow(steps: [Step("Customers", "Frontend"), Step("Frontend", "Backend"), Step("Frontend", "Database"), Step("Database", "Frontend", "Rows", "Reply")])).ShouldHaveSingleItem();
        SequenceFlow reduced = SequenceFlowVerifier.KeepConsistent([longer], _context, withoutBackend).ShouldHaveSingleItem();
        reduced.Steps.Select(step => (step.Number, step.Label)).ShouldBe([(1, "Does it"), (2, "Does it"), (3, "Rows")]);
    }

    [Fact]
    public void Keeping_flows_consistent_drops_a_flow_whose_actor_is_gone()
    {
        SequenceFlow flow = Verify(Flow()).ShouldHaveSingleItem();
        SystemContext withoutPeople = _context with { People = [] };

        SequenceFlowVerifier.KeepConsistent([flow], withoutPeople, _choices).ShouldBeEmpty();
    }
}

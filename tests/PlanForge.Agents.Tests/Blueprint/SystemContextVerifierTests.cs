using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Tests.TestData;

namespace PlanForge.Agents.Tests.Blueprint;

public sealed class SystemContextVerifierTests
{
    private const string Quote = "Customers place orders and the Payment gateway takes the money.";

    private static readonly RequirementsDigest _digest = DigestBuilder.WithQuote(Quote);

    private static readonly IReadOnlyList<TechChoice> _choices =
    [
        Choice("Frontend"),
        Choice("Backend"),
        Choice("Database"),
    ];

    private static TechChoice Choice(string layer) =>
        new(layer, "Tech", "Skill", "skill", OriginTag.PoolAligned, 1, false, "Why.", [], Replaces: null);

    private static ProposedContextItem Item(string name, params int[] evidence) => new(name, "Description.", evidence);

    private static ProposedRelationship Arrow(string fromKind, string from, string toKind, string to, string label = "Uses") =>
        new(fromKind, from, toKind, to, label);

    private static SystemContext Verify(
        ProposedContextItem[]? people = null, ProposedContextItem[]? externals = null, ProposedRelationship[]? arrows = null) =>
        SystemContextVerifier.Verify(new BlueprintProposal([], people ?? [], externals ?? [], arrows ?? [], []), _choices, _digest);

    [Fact]
    public void A_person_an_external_system_and_arrows_between_kept_elements_are_kept()
    {
        SystemContext context = Verify(
            [Item("Customers", 1)],
            [Item("Payment gateway", 1)],
            [Arrow("Person", "Customers", "Container", "Frontend", "Places orders"), Arrow("Container", "Backend", "ExternalSystem", "Payment gateway", "Charges")]);

        context.People.ShouldHaveSingleItem().Evidence.ShouldHaveSingleItem().Quote.ShouldBe(Quote);
        context.ExternalSystems.ShouldHaveSingleItem().Name.ShouldBe("Payment gateway");
        context.Relationships.Count.ShouldBe(2);
        context.Relationships[0].From.ShouldBe(new DiagramElementRef(DiagramElementKind.Person, "Customers"));
    }

    [Fact]
    public void An_arrow_to_a_part_that_is_not_in_the_blueprint_is_dropped_and_the_rest_stays()
    {
        SystemContext context = Verify(arrows:
        [
            Arrow("Container", "Backend", "Container", "Payment service"),
            Arrow("Container", "Frontend", "Container", "Backend"),
        ]);

        context.Relationships.ShouldHaveSingleItem().To.Name.ShouldBe("Backend");
    }

    [Fact]
    public void Layer_names_in_an_arrow_match_without_regard_to_case()
    {
        SystemContext context = Verify(arrows: [Arrow("container", "frontend", "Container", "BACKEND")]);

        Relationship arrow = context.Relationships.ShouldHaveSingleItem();
        arrow.From.Name.ShouldBe("Frontend");
        arrow.To.Name.ShouldBe("Backend");
    }

    [Fact]
    public void A_self_loop_a_duplicate_a_blank_label_and_an_unknown_kind_are_dropped()
    {
        SystemContext context = Verify(arrows:
        [
            Arrow("Container", "Backend", "Container", "Backend"),
            Arrow("Container", "Frontend", "Container", "Backend", "First"),
            Arrow("Container", "Frontend", "Container", "Backend", "Second"),
            Arrow("Container", "Backend", "Container", "Database", "  "),
            Arrow("Container", "Backend", "Container", new string('x', 5), "Uses"),
            Arrow("Server", "Backend", "Container", "Database"),
            Arrow("7", "Backend", "Container", "Database"),
        ]);

        context.Relationships.ShouldHaveSingleItem().Label.ShouldBe("First");
    }

    [Fact]
    public void A_label_of_sixty_characters_is_kept_and_sixty_one_is_dropped()
    {
        SystemContext context = Verify(arrows:
        [
            Arrow("Container", "Frontend", "Container", "Backend", new string('a', SystemContextVerifier.MaxLabelLength)),
            Arrow("Container", "Backend", "Container", "Database", new string('a', SystemContextVerifier.MaxLabelLength + 1)),
        ]);

        context.Relationships.ShouldHaveSingleItem().From.Name.ShouldBe("Frontend");
    }

    [Fact]
    public void A_person_with_an_unknown_evidence_id_is_dropped()
    {
        Verify([Item("Customers", 99)]).People.ShouldBeEmpty();
    }

    [Fact]
    public void A_person_with_no_evidence_is_dropped()
    {
        Verify([Item("Customers")]).People.ShouldBeEmpty();
    }

    [Fact]
    public void A_person_whose_cited_quote_does_not_name_them_is_dropped()
    {
        Verify([Item("Auditor", 1)]).People.ShouldBeEmpty();
    }

    [Fact]
    public void A_name_is_matched_in_the_quote_without_regard_to_case()
    {
        Verify([Item("payment GATEWAY", 1)]).People.ShouldHaveSingleItem();
    }

    [Fact]
    public void A_name_that_clashes_with_a_layer_or_an_earlier_item_is_dropped()
    {
        SystemContext context = Verify(
            [Item("Customers", 1), Item("customers", 1)],
            [Item("Customers", 1)]);

        context.People.ShouldHaveSingleItem();
        context.ExternalSystems.ShouldBeEmpty();
    }

    [Fact]
    public void A_name_equal_to_a_layer_is_dropped()
    {
        RequirementsDigest digest = DigestBuilder.WithQuote("The Backend team reviews orders.");

        SystemContext context = SystemContextVerifier.Verify(new BlueprintProposal([], [Item("Backend", 1)], [], [], []), _choices, digest);

        context.People.ShouldBeEmpty();
    }

    [Fact]
    public void A_blank_name_is_dropped()
    {
        Verify([Item("  ", 1)]).People.ShouldBeEmpty();
    }

    [Fact]
    public void A_name_shorter_than_the_minimum_is_dropped_and_one_at_the_minimum_is_kept()
    {
        string shortName = new('a', SystemContextVerifier.MinNameLength - 1);
        string minimumName = new('b', SystemContextVerifier.MinNameLength);
        RequirementsDigest digest = DigestBuilder.WithQuote($"The {shortName} and the {minimumName} sign off.");

        SystemContext context = SystemContextVerifier.Verify(
            new BlueprintProposal([], [Item(shortName, 1), Item(minimumName, 1)], [], [], []), _choices, digest);

        context.People.ShouldHaveSingleItem().Name.ShouldBe(minimumName);
    }

    [Fact]
    public void A_name_of_sixty_one_characters_is_dropped()
    {
        string longName = new('a', SystemContextVerifier.MaxNameLength + 1);
        RequirementsDigest digest = DigestBuilder.WithQuote($"The {longName} signs off.");

        SystemContext context = SystemContextVerifier.Verify(new BlueprintProposal([], [Item(longName, 1)], [], [], []), _choices, digest);

        context.People.ShouldBeEmpty();
    }

    [Fact]
    public void A_description_is_trimmed_to_one_hundred_and_twenty_characters()
    {
        ProposedContextItem item = new("Customers", new string('d', 200), [1]);

        SystemContext context = SystemContextVerifier.Verify(new BlueprintProposal([], [item], [], [], []), _choices, _digest);

        context.People.ShouldHaveSingleItem().Description.Length.ShouldBe(SystemContextVerifier.MaxDescriptionLength);
    }

    [Fact]
    public void Items_beyond_the_caps_are_dropped_in_proposal_order()
    {
        string quote = string.Join(' ', Enumerable.Range(1, 20).Select(number => $"Role{number} System{number}"));
        RequirementsDigest digest = DigestBuilder.WithQuote(quote);
        ProposedContextItem[] people = [.. Enumerable.Range(1, 20).Select(number => Item($"Role{number}", 1))];
        ProposedContextItem[] externals = [.. Enumerable.Range(1, 20).Select(number => Item($"System{number}", 1))];

        SystemContext context = SystemContextVerifier.Verify(new BlueprintProposal([], people, externals, [], []), _choices, digest);

        context.People.Count.ShouldBe(SystemContextVerifier.MaxPeople);
        context.People[0].Name.ShouldBe("Role1");
        context.ExternalSystems.Count.ShouldBe(SystemContextVerifier.MaxExternalSystems);
    }

    [Fact]
    public void Arrows_beyond_the_cap_are_dropped_in_proposal_order()
    {
        List<TechChoice> layers = [.. Enumerable.Range(1, 30).Select(number => Choice($"Layer{number}"))];
        ProposedRelationship[] arrows = [.. layers.Skip(1).Select(layer => Arrow("Container", "Layer1", "Container", layer.Layer, layer.Layer))];

        SystemContext context = SystemContextVerifier.Verify(new BlueprintProposal([], [], [], arrows, []), layers, _digest);

        context.Relationships.Count.ShouldBe(SystemContextVerifier.MaxRelationships);
        context.Relationships[0].Label.ShouldBe("Layer2");
    }

    [Fact]
    public void A_null_item_in_a_list_is_skipped()
    {
        SystemContext context = Verify(
            [.. new ProposedContextItem?[] { null, Item("Customers", 1) }.Cast<ProposedContextItem>()],
            arrows: [.. new ProposedRelationship?[] { null, Arrow("Container", "Frontend", "Container", "Backend") }.Cast<ProposedRelationship>()]);

        context.People.ShouldHaveSingleItem();
        context.Relationships.ShouldHaveSingleItem();
    }
}

using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Tests.Helpers.Planning;

public sealed class ArchitectureViewBuilderTests
{
    private static TechChoice Choice(string layer, ContainerKind kind, string responsibility = "") =>
        new(layer, $"{layer} tech", "Skill", "skill", OriginTag.PoolAligned, 1, false, "Why.", [], Replaces: null)
        {
            Kind = kind,
            Responsibility = responsibility,
        };

    private static Evidence Quote(int id) =>
        new(new EvidenceId(id), "Customers place orders.", new SourceLocation(Guid.Empty, "spec.pdf", null, 1, 1, 2, null));

    private static DiagramElementRef Container(string layer) => new(DiagramElementKind.Container, layer);

    private static DiagramElementRef Person(string name) => new(DiagramElementKind.Person, name);

    private static DiagramElementRef External(string name) => new(DiagramElementKind.ExternalSystem, name);

    private static DiagramNodeResponse Node(ArchitectureViewResponse view, string name) => view.Nodes.Single(node => node.Name == name);

    [Theory]
    [InlineData(ContainerKind.WebApp, "Front")]
    [InlineData(ContainerKind.MobileApp, "Front")]
    [InlineData(ContainerKind.Api, "Services")]
    [InlineData(ContainerKind.Service, "Services")]
    [InlineData(ContainerKind.Database, "Data")]
    [InlineData(ContainerKind.Queue, "Services")]
    [InlineData(ContainerKind.FileStorage, "Data")]
    [InlineData(ContainerKind.Cache, "Data")]
    [InlineData(ContainerKind.Identity, "Services")]
    public void A_container_goes_in_the_band_of_its_kind(ContainerKind kind, string band)
    {
        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(new TechBlueprint([Choice("Layer", kind)]));

        Node(view, "Layer").Band.ShouldBe(band);
    }

    [Theory]
    [InlineData(ContainerKind.Other, "Testing", "Delivery")]
    [InlineData(ContainerKind.Other, "Anything", "Delivery")]
    [InlineData(ContainerKind.Service, "Observability", "Delivery")]
    [InlineData(ContainerKind.Api, "CI/CD pipeline", "Delivery")]
    [InlineData(ContainerKind.Service, "Hosting", "Delivery")]
    [InlineData(ContainerKind.Service, "Notifications", "Services")]
    [InlineData(ContainerKind.Api, "Backend API", "Services")]
    [InlineData(ContainerKind.Identity, "Security", "Services")]
    [InlineData(ContainerKind.Database, "Build data", "Data")]
    [InlineData(ContainerKind.WebApp, "Test portal", "Front")]
    public void With_a_context_tooling_choices_go_in_the_delivery_band_and_runtime_parts_stay_in_theirs(ContainerKind kind, string layer, string band)
    {
        TechBlueprint blueprint = new([Choice(layer, kind)]) { Context = new SystemContext([], [], []) };

        Node(ArchitectureViewBuilder.Build(blueprint), layer).Band.ShouldBe(band);
    }

    [Fact]
    public void Only_delivery_nodes_carry_a_delivery_group()
    {
        TechBlueprint blueprint = new([Choice("Backend", ContainerKind.Api), Choice("Hosting", ContainerKind.Other), Choice("Unit testing", ContainerKind.Other)])
        {
            Context = new SystemContext([], [], []),
        };

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(blueprint);

        Node(view, "Backend").DeliveryGroup.ShouldBeNull();
        Node(view, "Hosting").DeliveryGroup.ShouldBe("HostingAndOps");
        Node(view, "Unit testing").DeliveryGroup.ShouldBe("Testing");
    }

    [Fact]
    public void An_arrow_that_touches_a_delivery_choice_is_dropped_and_the_others_stay()
    {
        TechBlueprint blueprint = new([Choice("Backend", ContainerKind.Api), Choice("Hosting", ContainerKind.Other), Choice("Database", ContainerKind.Database)])
        {
            Context = new SystemContext(
                [],
                [],
                [
                    new Relationship(Container("Backend"), Container("Hosting"), "Runs on"),
                    new Relationship(Container("Hosting"), Container("Backend"), "Hosts"),
                    new Relationship(Container("Backend"), Container("Database"), "Reads and writes"),
                ]),
        };

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(blueprint);

        view.Relationships.ShouldHaveSingleItem().Label.ShouldBe("Reads and writes");
        Node(view, "Hosting").Band.ShouldBe("Delivery");
        view.Nodes[^1].Name.ShouldBe("Hosting");
    }

    [Fact]
    public void A_container_node_carries_its_layer_kind_and_responsibility()
    {
        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(new TechBlueprint([Choice("Backend", ContainerKind.Api, "Order rules")]));

        DiagramNodeResponse node = view.Nodes.ShouldHaveSingleItem();
        node.Id.ShouldBe("C1");
        node.Type.ShouldBe("Container");
        node.Layer.ShouldBe("Backend");
        node.ContainerKind.ShouldBe("Api");
        node.Description.ShouldBe("Order rules");
        node.Evidence.ShouldBeEmpty();
    }

    [Fact]
    public void People_and_external_systems_get_their_own_ids_bands_and_evidence()
    {
        TechBlueprint blueprint = new([Choice("Backend", ContainerKind.Api)])
        {
            Context = new SystemContext(
                [new ContextPerson("Customer", "Orders.", [Quote(1)])],
                [new ExternalSystem("Payment gateway", "Takes payments.", [Quote(2)])],
                []),
        };

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(blueprint);

        DiagramNodeResponse person = Node(view, "Customer");
        person.Id.ShouldBe("P1");
        person.Band.ShouldBe("People");
        person.Layer.ShouldBeNull();
        person.Evidence.ShouldHaveSingleItem().EvidenceId.ShouldBe("E1");
        DiagramNodeResponse external = Node(view, "Payment gateway");
        external.Id.ShouldBe("X1");
        external.Band.ShouldBe("External");
        view.Legacy.ShouldBeFalse();
    }

    [Fact]
    public void Arrows_are_mapped_to_node_ids_and_an_arrow_to_a_missing_node_is_skipped()
    {
        TechBlueprint blueprint = new([Choice("Frontend", ContainerKind.WebApp), Choice("Backend", ContainerKind.Api)])
        {
            Context = new SystemContext(
                [],
                [],
                [
                    new Relationship(Container("Frontend"), Container("Backend"), "Calls"),
                    new Relationship(Container("Backend"), Container("Ghost"), "Lost"),
                ]),
        };

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(blueprint);

        view.Relationships.ShouldBe([new DiagramRelationshipResponse("C1", "C2", "Calls", 1)]);
    }

    [Fact]
    public void Nodes_in_a_band_are_ordered_by_the_barycentre_of_their_neighbours_above()
    {
        TechBlueprint blueprint = new(
            [Choice("Alpha", ContainerKind.Api), Choice("Beta", ContainerKind.Api), Choice("Gamma", ContainerKind.Api)])
        {
            Context = new SystemContext(
                [new ContextPerson("Anna", "", [Quote(1)]), new ContextPerson("Bert", "", [Quote(1)])],
                [],
                [
                    new Relationship(Person("Anna"), Container("Gamma"), "Uses"),
                    new Relationship(Person("Bert"), Container("Alpha"), "Uses"),
                ]),
        };

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(blueprint);

        // Anna is first, so Gamma (her neighbour) leads; Alpha follows Bert; Beta has no neighbour and goes last.
        view.Nodes.Where(node => node.Band == "Services").OrderBy(node => node.Order).Select(node => node.Name)
            .ShouldBe(["Gamma", "Alpha", "Beta"]);
    }

    [Fact]
    public void Nodes_with_the_same_barycentre_are_ordered_by_name()
    {
        TechBlueprint blueprint = new([Choice("Zeta", ContainerKind.Api), Choice("alpha", ContainerKind.Api), Choice("Mid", ContainerKind.Api)]);

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(blueprint);

        view.Nodes.OrderBy(node => node.Order).Select(node => node.Name).ShouldBe(["alpha", "Mid", "Zeta"]);
    }

    [Fact]
    public void Ids_follow_the_blueprint_order_and_the_result_is_the_same_every_time()
    {
        TechBlueprint blueprint = new([Choice("Zeta", ContainerKind.Api), Choice("Alpha", ContainerKind.Database)])
        {
            Context = new SystemContext([], [new ExternalSystem("Bank", "", [Quote(1)])], [new Relationship(Container("Zeta"), External("Bank"), "Pays")]),
        };

        ArchitectureViewResponse first = ArchitectureViewBuilder.Build(blueprint);
        ArchitectureViewResponse second = ArchitectureViewBuilder.Build(blueprint);

        Node(first, "Zeta").Id.ShouldBe("C1");
        Node(first, "Alpha").Id.ShouldBe("C2");
        first.Nodes.Select(node => (node.Id, node.Order)).ShouldBe(second.Nodes.Select(node => (node.Id, node.Order)));
        first.Nodes.Select(node => node.Band).ShouldBe(["Services", "Data", "External"]);
    }

    [Fact]
    public void A_blueprint_without_context_is_legacy_with_every_container_in_services_and_no_arrows()
    {
        TechBlueprint legacy = new([Choice("Frontend", ContainerKind.Other), Choice("Database", ContainerKind.Other)]);

        ArchitectureViewResponse view = ArchitectureViewBuilder.Build(legacy);

        view.Legacy.ShouldBeTrue();
        view.Relationships.ShouldBeEmpty();
        view.Nodes.ShouldAllBe(node => node.Band == "Services" && node.Type == "Container");
        view.Nodes.Count.ShouldBe(2);
    }
}

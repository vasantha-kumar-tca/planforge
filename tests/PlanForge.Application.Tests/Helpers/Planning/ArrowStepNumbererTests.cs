using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Tests.Helpers.Planning;

public sealed class ArrowStepNumbererTests
{
    private static Evidence Quote(int id) =>
        new(new EvidenceId(id), "Customers place orders.", new SourceLocation(Guid.Empty, "spec.pdf", null, 1, 1, 2, null));

    private static TechChoice Choice(string layer, ContainerKind kind) =>
        new(layer, $"{layer} tech", "Skill", "skill", OriginTag.PoolAligned, 1, false, "Why.", [], Replaces: null) { Kind = kind };

    private static Relationship Arrow(DiagramElementKind fromKind, string from, DiagramElementKind toKind, string to, string label) =>
        new(new DiagramElementRef(fromKind, from), new DiagramElementRef(toKind, to), label);

    private static Relationship Link(string from, string to, string label) =>
        Arrow(DiagramElementKind.Container, from, DiagramElementKind.Container, to, label);

    private static ContextPerson Anna => new("Anna", "", [Quote(1)]);

    private static string[] Story(ArchitectureViewResponse view) => [.. view.Relationships.Select(arrow => $"{arrow.Step}:{arrow.Label}")];

    private static ArchitectureViewResponse Build(IReadOnlyList<ContextPerson> people, IReadOnlyList<ExternalSystem> externals, IReadOnlyList<Relationship> arrows, params TechChoice[] choices) =>
        ArchitectureViewBuilder.Build(new TechBlueprint(choices) { Context = new SystemContext(people, externals, arrows) });

    [Fact]
    public void The_story_starts_at_the_people_and_follows_the_arrows_breadth_first()
    {
        ArchitectureViewResponse view = Build(
            [Anna],
            [],
            [
                Link("Backend", "Database", "Stores"),
                Arrow(DiagramElementKind.Person, "Anna", DiagramElementKind.Container, "Frontend", "Opens"),
                Link("Frontend", "Backend", "Calls"),
            ],
            Choice("Frontend", ContainerKind.WebApp),
            Choice("Backend", ContainerKind.Api),
            Choice("Database", ContainerKind.Database));

        Story(view).ShouldBe(["1:Opens", "2:Calls", "3:Stores"]);
    }

    [Fact]
    public void Arrows_leaving_a_node_are_numbered_by_target_band_then_order_then_label()
    {
        ArchitectureViewResponse view = Build(
            [Anna],
            [new ExternalSystem("Bank", "", [Quote(1)])],
            [
                Arrow(DiagramElementKind.Person, "Anna", DiagramElementKind.Container, "Backend", "Uses"),
                Arrow(DiagramElementKind.Container, "Backend", DiagramElementKind.ExternalSystem, "Bank", "Pays"),
                Link("Backend", "Database", "Writes"),
                Link("Backend", "Database", "Reads"),
            ],
            Choice("Backend", ContainerKind.Api),
            Choice("Database", ContainerKind.Database));

        Story(view).ShouldBe(["1:Uses", "2:Reads", "3:Writes", "4:Pays"]);
    }

    [Fact]
    public void Arrows_the_walk_never_reaches_come_last_in_source_target_label_order()
    {
        ArchitectureViewResponse view = Build(
            [Anna],
            [],
            [
                Link("Worker", "Database", "Writes"),
                Arrow(DiagramElementKind.Person, "Anna", DiagramElementKind.Container, "Backend", "Uses"),
                Link("Cache", "Database", "Warms"),
            ],
            Choice("Backend", ContainerKind.Api),
            Choice("Worker", ContainerKind.Service),
            Choice("Cache", ContainerKind.Cache),
            Choice("Database", ContainerKind.Database));

        // Worker (Services, order 1) comes before Cache (Data, order 0): the band decides first.
        Story(view).ShouldBe(["1:Uses", "2:Writes", "3:Warms"]);
    }

    [Fact]
    public void With_no_people_the_walk_starts_at_the_nodes_nothing_points_at()
    {
        ArchitectureViewResponse view = Build(
            [],
            [],
            [Link("Backend", "Database", "Stores"), Link("Frontend", "Backend", "Calls")],
            Choice("Frontend", ContainerKind.WebApp),
            Choice("Backend", ContainerKind.Api),
            Choice("Database", ContainerKind.Database));

        Story(view).ShouldBe(["1:Calls", "2:Stores"]);
    }

    [Fact]
    public void In_a_cycle_every_arrow_gets_one_step_and_the_walk_ends()
    {
        ArchitectureViewResponse view = Build(
            [],
            [],
            [Link("Api", "Service", "Asks"), Link("Service", "Api", "Answers")],
            Choice("Api", ContainerKind.Api),
            Choice("Service", ContainerKind.Service));

        view.Relationships.Select(arrow => arrow.Step).ShouldBe([1, 2]);
    }

    [Fact]
    public void Steps_start_at_one_have_no_gaps_and_are_the_same_on_every_run()
    {
        TechBlueprint blueprint = new([Choice("Backend", ContainerKind.Api), Choice("Database", ContainerKind.Database)])
        {
            Context = new SystemContext(
                [Anna],
                [],
                [
                    Arrow(DiagramElementKind.Person, "Anna", DiagramElementKind.Container, "Backend", "Uses"),
                    Link("Backend", "Database", "Stores"),
                ]),
        };

        ArchitectureViewResponse first = ArchitectureViewBuilder.Build(blueprint);
        ArchitectureViewResponse second = ArchitectureViewBuilder.Build(blueprint);

        first.Relationships.Select(arrow => arrow.Step).ShouldBe([1, 2]);
        second.Relationships.ShouldBe(first.Relationships);
    }

    [Fact]
    public void A_blueprint_without_arrows_has_no_steps()
    {
        ArchitectureViewBuilder.Build(new TechBlueprint([Choice("Backend", ContainerKind.Api)])).Relationships.ShouldBeEmpty();
    }
}

using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Builds the C4 container diagram of a blueprint. Each node goes in a band, and the nodes of a band are ordered by the
/// barycentre of their neighbours in the bands above (ADR 0067): the mean order of those neighbours, with ties broken by
/// name. Bands are placed from the top: People, Front, Services (queues included), Data, External, then Delivery (tooling choices outside the boundary,
/// see <see cref="DeliveryLayerClassifier"/>; they get no arrows). <see cref="ArrowStepNumberer"/> numbers the arrows. The result depends only on the blueprint.
/// </summary>
internal static class ArchitectureViewBuilder
{
    private const string PeopleBand = "People";
    private const string FrontBand = "Front";
    private const string ServicesBand = "Services";
    private const string DataBand = "Data";
    private const string ExternalBand = "External";
    private const string DeliveryBand = "Delivery";

    private static readonly string[] _bandsTopDown = [PeopleBand, FrontBand, ServicesBand, DataBand, ExternalBand, DeliveryBand];

    /// <summary>Builds the diagram view. A blueprint without context yields containers only, and <c>Legacy</c> is true.</summary>
    public static ArchitectureViewResponse Build(TechBlueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(blueprint);

        SystemContext? context = blueprint.Context;
        List<Draft> drafts =
        [
            .. (context?.People ?? []).Select((person, index) => PersonDraft(person, index)),
            .. blueprint.Choices.Select((choice, index) => ContainerDraft(choice, index, separateDelivery: context is not null)),
            .. (context?.ExternalSystems ?? []).Select((external, index) => ExternalDraft(external, index)),
        ];

        List<DiagramRelationshipResponse> relationships = [.. (context?.Relationships ?? []).Select(arrow => ToResponse(arrow, drafts)).OfType<DiagramRelationshipResponse>()];
        Dictionary<string, int> orders = Order(drafts, relationships);

        List<DiagramNodeResponse> nodes =
        [
            .. drafts
                .OrderBy(draft => Array.IndexOf(_bandsTopDown, draft.Band))
                .ThenBy(draft => orders[draft.Id])
                .Select(draft => draft.ToNode(orders[draft.Id])),
        ];

        return new ArchitectureViewResponse(nodes, ArrowStepNumberer.Number(nodes, relationships), Legacy: context is null);
    }

    private static Draft PersonDraft(ContextPerson person, int index) => new(
        $"P{index + 1}", DiagramElementKind.Person, "Person", person.Name, person.Description, PeopleBand, null, null, person.Evidence);

    private static Draft ExternalDraft(ExternalSystem external, int index) => new(
        $"X{index + 1}", DiagramElementKind.ExternalSystem, "ExternalSystem", external.Name, external.Description, ExternalBand, null, null, external.Evidence);

    // A blueprint made before diagrams has no context and its kinds default to Other, so it keeps the kind-only bands.
    private static Draft ContainerDraft(TechChoice choice, int index, bool separateDelivery) => new(
        $"C{index + 1}", DiagramElementKind.Container, "Container", choice.Layer, choice.Responsibility,
        separateDelivery && DeliveryLayerClassifier.IsDelivery(choice) ? DeliveryBand : BandOf(choice.Kind),
        choice.Layer, choice.Kind.ToString(), [],
        separateDelivery && DeliveryLayerClassifier.IsDelivery(choice) ? DeliveryGroupClassifier.GroupOf(choice).ToString() : null);

    // A queue carries events between application parts, so it sits in the Application tier, not the Data tier (ADR 0069).
    private static string BandOf(ContainerKind kind) => kind switch
    {
        ContainerKind.WebApp or ContainerKind.MobileApp => FrontBand,
        ContainerKind.Database or ContainerKind.FileStorage or ContainerKind.Cache => DataBand,
        _ => ServicesBand,
    };

    private static DiagramRelationshipResponse? ToResponse(Relationship arrow, List<Draft> drafts)
    {
        Draft? from = drafts.FirstOrDefault(draft => draft.Is(arrow.From));
        Draft? to = drafts.FirstOrDefault(draft => draft.Is(arrow.To));

        return from is null || to is null || from.Band == DeliveryBand || to.Band == DeliveryBand ? null : new DiagramRelationshipResponse(from.Id, to.Id, arrow.Label, Step: 0);
    }

    private static Dictionary<string, int> Order(List<Draft> drafts, List<DiagramRelationshipResponse> relationships)
    {
        Dictionary<string, int> orders = [];
        foreach (string band in _bandsTopDown)
        {
            List<Draft> inBand = [.. drafts.Where(draft => draft.Band == band)];
            List<Draft> sorted =
            [
                .. inBand
                    .OrderBy(draft => Barycentre(draft, relationships, orders))
                    .ThenBy(draft => draft.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(draft => draft.Name, StringComparer.Ordinal),
            ];
            foreach ((Draft draft, int position) in sorted.Select((draft, position) => (draft, position)))
            {
                orders[draft.Id] = position;
            }
        }

        return orders;
    }

    // Only neighbours in bands already placed count. A node with none sorts last, so it never pulls others sideways.
    private static double Barycentre(Draft draft, List<DiagramRelationshipResponse> relationships, Dictionary<string, int> placed)
    {
        List<int> neighbours =
        [
            .. relationships
                .Select(arrow => arrow.FromId == draft.Id ? arrow.ToId : arrow.ToId == draft.Id ? arrow.FromId : null)
                .OfType<string>()
                .Where(placed.ContainsKey)
                .Select(id => placed[id]),
        ];

        return neighbours.Count == 0 ? double.MaxValue : neighbours.Average();
    }

    private sealed record Draft(
        string Id,
        DiagramElementKind Kind,
        string Type,
        string Name,
        string Description,
        string Band,
        string? Layer,
        string? ContainerKind,
        IReadOnlyList<Evidence> Evidence,
        string? DeliveryGroup = null)
    {
        public bool Is(DiagramElementRef reference) =>
            Kind == reference.Kind && string.Equals(Name, reference.Name, StringComparison.OrdinalIgnoreCase);

        public DiagramNodeResponse ToNode(int order) => new(
            Id, Type, Name, Description, Band, order, Layer, ContainerKind, [.. Evidence.Select(BlueprintMappings.ToResponse)], DeliveryGroup);
    }
}

using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Models.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Builds the flows view of a blueprint. Participants are ordered the way a sequence diagram reads: the actor first when it is a
/// person, other people by first appearance, then our parts (containers) by first appearance, then external systems by first
/// appearance (an external actor first among them). A step whose end no longer matches a shown choice or kept element is skipped
/// and the others are renumbered 1..n. Pure: the result depends only on the blueprint.
/// </summary>
internal static class FlowViewBuilder
{
    /// <summary>Builds the view. A blueprint without context or flows was made before flows existed.</summary>
    public static FlowsViewResponse Build(TechBlueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(blueprint);

        IReadOnlyList<SequenceFlow>? flows = blueprint.Context?.Flows;
        if (blueprint.Context is null || flows is null)
        {
            return new FlowsViewResponse(MadeBeforeFlows: true, []);
        }

        HashSet<DiagramElementRef> shown =
        [
            .. blueprint.Context.People.Select(person => new DiagramElementRef(DiagramElementKind.Person, person.Name)),
            .. blueprint.Choices.Select(choice => new DiagramElementRef(DiagramElementKind.Container, choice.Layer)),
            .. blueprint.Context.ExternalSystems.Select(external => new DiagramElementRef(DiagramElementKind.ExternalSystem, external.Name)),
        ];

        List<FlowViewResponse> items = [.. flows.Select(flow => ToView(flow, shown, blueprint.Choices)).OfType<FlowViewResponse>()];

        return new FlowsViewResponse(MadeBeforeFlows: false, items);
    }

    private static FlowViewResponse? ToView(SequenceFlow flow, HashSet<DiagramElementRef> shown, IReadOnlyList<TechChoice> choices)
    {
        List<FlowStep> steps = [.. flow.Steps.Where(step => shown.Contains(step.From) && shown.Contains(step.To))];
        if (steps.Count == 0 || !shown.Contains(flow.Actor))
        {
            return null;
        }

        List<DiagramElementRef> participants = Participants(flow.Actor, steps);

        return new FlowViewResponse(
            flow.Name,
            [.. participants.Select(participant => ToParticipant(participant, choices))],
            [.. steps.Select((step, index) => new FlowStepResponse(
                index + 1, participants.IndexOf(step.From), participants.IndexOf(step.To), step.Label, step.Kind.ToString()))],
            [.. flow.Evidence.Select(BlueprintMappings.ToResponse)]);
    }

    private static List<DiagramElementRef> Participants(DiagramElementRef actor, List<FlowStep> steps)
    {
        List<DiagramElementRef> byAppearance = [actor, .. steps.SelectMany(step => new[] { step.From, step.To })];
        List<DiagramElementRef> distinct = [.. byAppearance.Distinct()];

        return
        [
            .. distinct.Where(reference => reference.Kind == DiagramElementKind.Person),
            .. distinct.Where(reference => reference.Kind == DiagramElementKind.Container),
            .. distinct.Where(reference => reference.Kind == DiagramElementKind.ExternalSystem),
        ];
    }

    private static FlowParticipantResponse ToParticipant(DiagramElementRef participant, IReadOnlyList<TechChoice> choices)
    {
        if (participant.Kind != DiagramElementKind.Container)
        {
            return new FlowParticipantResponse(participant.Kind.ToString(), participant.Name, Layer: null, ContainerKind: null);
        }

        TechChoice choice = choices.First(candidate => string.Equals(candidate.Layer, participant.Name, StringComparison.OrdinalIgnoreCase));

        return new FlowParticipantResponse(participant.Kind.ToString(), choice.Layer, choice.Layer, choice.Kind.ToString());
    }
}

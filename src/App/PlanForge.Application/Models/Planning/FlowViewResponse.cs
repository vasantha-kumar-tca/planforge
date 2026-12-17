namespace PlanForge.Application.Models.Planning;

/// <summary>
/// One verified flow. <paramref name="Participants"/> are the columns of the diagram in drawing order (the actor first,
/// then our parts, then external systems), and each step's From and To index into them. <paramref name="Evidence"/> are the quotes
/// that name the actor.
/// </summary>
public sealed record FlowViewResponse(
    string Name,
    IReadOnlyList<FlowParticipantResponse> Participants,
    IReadOnlyList<FlowStepResponse> Steps,
    IReadOnlyList<BlueprintEvidenceResponse> Evidence);

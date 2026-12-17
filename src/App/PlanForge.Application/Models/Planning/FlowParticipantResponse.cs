namespace PlanForge.Application.Models.Planning;

/// <summary>
/// One column of a flow diagram. <paramref name="Type"/> is Person, Container or ExternalSystem. For a container,
/// <paramref name="Name"/> is its layer, and <paramref name="Layer"/> and <paramref name="ContainerKind"/> are set; both are null otherwise.
/// </summary>
public sealed record FlowParticipantResponse(string Type, string Name, string? Layer, string? ContainerKind);

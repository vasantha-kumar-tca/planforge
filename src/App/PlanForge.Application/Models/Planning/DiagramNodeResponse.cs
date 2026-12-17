namespace PlanForge.Application.Models.Planning;

/// <summary>
/// One shape of the diagram. <paramref name="Id"/> is P1, C1 or X1. <paramref name="Type"/> is Person, Container or
/// ExternalSystem. <paramref name="Band"/> is People, Front, Services, Data, External or Delivery, and <paramref name="Order"/> is the
/// position within the band, left to right. A container's <paramref name="Name"/> is its layer, its
/// <paramref name="Description"/> is the responsibility, and <paramref name="Layer"/> and <paramref name="ContainerKind"/> are set;
/// both are null for the other types. <paramref name="DeliveryGroup"/> (SourceAndCiCd, Testing, HostingAndOps, Security or OtherTooling) is set
/// for Delivery nodes only.
/// </summary>
public sealed record DiagramNodeResponse(
    string Id,
    string Type,
    string Name,
    string Description,
    string Band,
    int Order,
    string? Layer,
    string? ContainerKind,
    IReadOnlyList<BlueprintEvidenceResponse> Evidence,
    string? DeliveryGroup = null);

namespace PlanForge.Application.Models.Planning;

/// <summary>
/// The key user flows of a blueprint, each drawn as a sequence diagram. <paramref name="MadeBeforeFlows"/> is true for a
/// blueprint stored before flows existed, which is different from one whose run found none (<paramref name="Items"/> empty).
/// </summary>
public sealed record FlowsViewResponse(bool MadeBeforeFlows, IReadOnlyList<FlowViewResponse> Items);

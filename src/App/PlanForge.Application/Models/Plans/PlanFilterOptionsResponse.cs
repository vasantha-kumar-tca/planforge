namespace PlanForge.Application.Models.Plans;

/// <summary>The choices of the filter bar. They cover the whole plan, whatever filter is on.</summary>
public sealed record PlanFilterOptionsResponse(IReadOnlyList<MemberOptionResponse> People, IReadOnlyList<string> Layers);

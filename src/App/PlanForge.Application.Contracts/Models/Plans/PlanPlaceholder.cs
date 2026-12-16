using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Application.Contracts.Models.Plans;

/// <summary>
/// A person a What-If change added to one plan version only, for example "Senior Angular developer". The placeholder
/// also has a normal row in the version's pool, so allocation treats it like any member; this record keeps its label,
/// because the Resource Pool has no row for it.
/// </summary>
/// <param name="MemberId">The ID made for the placeholder; it is also its pool row's ID.</param>
/// <param name="Label">The plain-text name shown for it.</param>
public sealed record PlanPlaceholder(MemberId MemberId, string Label);

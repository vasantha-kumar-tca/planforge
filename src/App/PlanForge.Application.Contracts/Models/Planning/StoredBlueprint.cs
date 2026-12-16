using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>The blueprint of a run as stored: what the architect proposed and, once the user approved, what was approved.</summary>
public sealed record StoredBlueprint(TechBlueprint Proposed, TechBlueprint? Approved, DateTimeOffset? ApprovedAt);

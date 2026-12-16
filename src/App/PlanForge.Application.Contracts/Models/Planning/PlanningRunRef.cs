using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>A run and its owner: all startup recovery needs to open the owner's scope.</summary>
public sealed record PlanningRunRef(PlanningRunId RunId, UserId OwnerId);

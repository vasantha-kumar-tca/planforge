namespace PlanForge.Domain.Planning;

/// <summary>Who a planning run is for (ADR 0060). Stored as text, so the names are part of the data.</summary>
public enum PlanningScopeMode
{
    /// <summary>Every member of the pool shapes the blueprint and can get tasks. What planning did before scopes.</summary>
    EntirePool,

    /// <summary>Only the members of the picked teams shape the blueprint and get tasks.</summary>
    Teams,

    /// <summary>The blueprint ignores the pool's skills; tasks still go to the whole pool.</summary>
    BestTechnology,
}

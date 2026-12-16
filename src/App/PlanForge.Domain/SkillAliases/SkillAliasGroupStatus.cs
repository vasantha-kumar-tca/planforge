namespace PlanForge.Domain.SkillAliases;

/// <summary>Where an alias group is in its review. Only <see cref="Confirmed"/> groups affect matching and counts.</summary>
public enum SkillAliasGroupStatus
{
    /// <summary>Proposed by the assistant and waiting for the delivery manager.</summary>
    Suggested,

    /// <summary>Accepted, or created by hand: the names mean the same skill.</summary>
    Confirmed,

    /// <summary>Declined. Kept so the same suggestion is not made again.</summary>
    Rejected,
}

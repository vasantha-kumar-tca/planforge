namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Why a technology is in the blueprint. C# sets it; the model never does.</summary>
public enum OriginTag
{
    /// <summary>The documents require it.</summary>
    Mandated,

    /// <summary>The documents prefer it.</summary>
    Preferred,

    /// <summary>The documents say nothing, and at least one pool member holds the skill.</summary>
    PoolAligned,

    /// <summary>The documents say nothing, and no pool member holds the skill.</summary>
    Recommended,
}

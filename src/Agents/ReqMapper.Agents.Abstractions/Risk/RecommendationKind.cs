namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>What the reviewer recommends for a task nobody can take.</summary>
public enum RecommendationKind
{
    /// <summary>Bring in a person who holds the skill.</summary>
    Hire,

    /// <summary>Train a named member who holds the skill below the needed level.</summary>
    Upskill,
}

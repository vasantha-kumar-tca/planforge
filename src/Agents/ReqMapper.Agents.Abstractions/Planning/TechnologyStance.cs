namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>How firmly the documents ask for a technology.</summary>
public enum TechnologyStance
{
    /// <summary>The documents require it: a contract, a client standard or an existing system.</summary>
    Mandated,

    /// <summary>The documents state a preference without requiring it.</summary>
    Preferred,
}

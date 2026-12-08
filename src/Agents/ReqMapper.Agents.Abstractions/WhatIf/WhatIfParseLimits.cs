namespace ReqMapper.Agents.Abstractions.WhatIf;

/// <summary>Limits of a What-If message that the library and its host both enforce, so the two can never disagree.</summary>
public static class WhatIfParseLimits
{
    /// <summary>The most changes one What-If message may hold: the parser reads at most this many, and a host accepts at most this many to check or apply.</summary>
    public const int MaxChanges = 10;
}

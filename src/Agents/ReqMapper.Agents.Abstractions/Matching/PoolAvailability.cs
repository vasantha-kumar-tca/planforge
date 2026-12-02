namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>The pool as the allocator needs it: members with capacity, and the confirmed skill aliases.</summary>
/// <param name="Members">Every member of the pool.</param>
/// <param name="AliasGroups">Confirmed groups of skill keys that mean the same skill.</param>
public sealed record PoolAvailability(
    IReadOnlyList<MemberAvailability> Members,
    IReadOnlyList<ConfirmedAliasGroup> AliasGroups);

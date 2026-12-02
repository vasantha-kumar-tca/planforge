namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>The identifier of a pool member, as the host knows it.</summary>
/// <param name="Value">The underlying identifier.</param>
public readonly record struct MemberId(Guid Value);

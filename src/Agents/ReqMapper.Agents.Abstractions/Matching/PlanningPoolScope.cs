namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>Which part of the resource pool a planning run reads, and how the architect treats the pool's skills.</summary>
/// <param name="MemberIds">The members the run may read and allocate to, or <see langword="null"/> for the whole pool.</param>
/// <param name="Strategy">How the Solution Architect treats the pool's skills.</param>
public sealed record PlanningPoolScope(IReadOnlyList<MemberId>? MemberIds, BlueprintStrategy Strategy)
{
    /// <summary>The whole pool, preferring its skills: the behaviour of a run with no chosen scope.</summary>
    public static PlanningPoolScope EntirePool { get; } = new(null, BlueprintStrategy.PreferPoolSkills);
}

using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Blueprint;

/// <summary>
/// The rule that gives a blueprint choice its origin tag. A choice that points at a technology of the digest takes
/// that technology's stance; any other choice is pool-aligned when someone in the pool holds the skill, else
/// recommended. When the run ignores the pool's skills (<see cref="BlueprintStrategy.BestTechnicalFit"/>) no choice is pool-aligned. The model never names an origin.
/// </summary>
internal static class OriginTagPolicy
{
    /// <summary>The origin of a choice.</summary>
    /// <param name="documentTechnology">The digest technology the choice points at, or <see langword="null"/>.</param>
    /// <param name="poolHolderCount">How many pool members hold the choice's skill.</param>
    /// <param name="strategy">How the run treats the pool's skills.</param>
    public static OriginTag Derive(TechEvidence? documentTechnology, int poolHolderCount, BlueprintStrategy strategy)
    {
        if (documentTechnology is not null)
        {
            return documentTechnology.Stance == TechnologyStance.Mandated ? OriginTag.Mandated : OriginTag.Preferred;
        }

        return strategy == BlueprintStrategy.PreferPoolSkills && poolHolderCount > 0 ? OriginTag.PoolAligned : OriginTag.Recommended;
    }

    /// <summary>A skill nobody in the pool holds is a potential gap.</summary>
    public static bool IsPotentialGap(int poolHolderCount) => poolHolderCount == 0;
}

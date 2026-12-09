using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Abstractions.BlueprintDiscussion;

/// <summary>A change that passed the library's checks, with the facts C# worked out about it.</summary>
/// <param name="Layer">The layer to change, spelled as the blueprint spells it.</param>
/// <param name="CurrentTechnology">The technology the layer has now (the pending swap, else the proposed choice).</param>
/// <param name="Technology">The technology proposed for it.</param>
/// <param name="SkillName">The skill it needs.</param>
/// <param name="Reason">Why the advisor proposed it.</param>
/// <param name="PoolHolderCount">How many pool members hold the skill, counted by C#.</param>
/// <param name="OriginIfAccepted">The origin tag the choice would get, derived by C#.</param>
/// <param name="PotentialGap">Whether no pool member holds the skill.</param>
public sealed record ProposedBlueprintChange(
    string Layer,
    string CurrentTechnology,
    string Technology,
    string SkillName,
    string Reason,
    int PoolHolderCount,
    OriginTag OriginIfAccepted,
    bool PotentialGap);

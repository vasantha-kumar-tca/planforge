namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>One technology chosen for one layer of the solution, with everything C# worked out about it.</summary>
/// <param name="Layer">The layer, for example "Hosting". Unique within the blueprint.</param>
/// <param name="Technology">The chosen technology.</param>
/// <param name="SkillName">The skill a person needs to build with it, as the model or user wrote it.</param>
/// <param name="SkillKey">The host's key for <paramref name="SkillName"/>.</param>
/// <param name="Origin">Why it is chosen, derived by C#.</param>
/// <param name="PoolHolderCount">How many pool members hold the skill, counted by C#.</param>
/// <param name="PotentialGap">Whether no pool member holds the skill.</param>
/// <param name="Rationale">One line explaining the choice.</param>
/// <param name="Evidence">The verified passages behind it; empty for a choice the user made.</param>
/// <param name="Replaces">The proposed choice this one replaced, or <see langword="null"/>.</param>
public sealed record TechChoice(
    string Layer,
    string Technology,
    string SkillName,
    string SkillKey,
    OriginTag Origin,
    int PoolHolderCount,
    bool PotentialGap,
    string Rationale,
    IReadOnlyList<Evidence> Evidence,
    ReplacedChoice? Replaces);

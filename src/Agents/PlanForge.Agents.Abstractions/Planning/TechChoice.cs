using PlanForge.Agents.Abstractions.ExternalTools;

namespace PlanForge.Agents.Abstractions.Planning;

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
/// <remarks>Also carries <see cref="ExternalReferences"/>, set by C# from tool results.</remarks>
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
    ReplacedChoice? Replaces)
{
    /// <summary>Pages of an external source the model cited and a tool of the same agent step returned. Empty when none. An init property, so stored JSON without it still reads.</summary>
    public IReadOnlyList<ExternalReference> ExternalReferences { get; init; } = [];

    /// <summary>The C4 shape of the choice. <see cref="ContainerKind.Other"/> when unknown, and for choices stored before diagrams.</summary>
    public ContainerKind Kind { get; init; } = ContainerKind.Other;

    /// <summary>What the container does, in at most 120 characters. Empty when unknown, and for choices stored before diagrams.</summary>
    public string Responsibility { get; init; } = "";
}

namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>What <see cref="ISkillHolderCounter"/> counts, over which members and groups.</summary>
/// <param name="Members">The pool members and the skills each holds.</param>
/// <param name="ConfirmedGroups">
/// The confirmed alias groups. Suggested and rejected groups must not be passed: they change nothing.
/// No skill key may appear in two groups.
/// </param>
/// <param name="SkillKeys">The normalised skill keys to count.</param>
/// <param name="MinimumProficiency">The lowest proficiency that makes a member a holder.</param>
public sealed record SkillHolderQuery(
    IReadOnlyList<PoolMemberSkills> Members,
    IReadOnlyList<ConfirmedAliasGroup> ConfirmedGroups,
    IReadOnlyList<string> SkillKeys,
    int MinimumProficiency);

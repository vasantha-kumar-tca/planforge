using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ReqMapper.Agents.Agents.SkillAliasSuggester;

/// <summary>What the model proposes: groups of skill names that mean the same skill. Unverified.</summary>
/// <param name="Groups">The proposed groups; empty when the model finds none.</param>
internal sealed record AliasProposal(
    [property: JsonRequired, Description("The proposed groups. An empty list when no listed names mean the same skill.")]
    IReadOnlyList<AliasProposalGroup> Groups);

/// <summary>One proposed group, as the model wrote it.</summary>
/// <param name="CanonicalName">The name the group should be known by.</param>
/// <param name="Aliases">Listed names that mean the same skill, copied exactly from the input.</param>
internal sealed record AliasProposalGroup(
    [property: JsonRequired, Description("The name the group should be known by. Prefer one of the listed names.")]
    string CanonicalName,
    [property: JsonRequired, Description("Listed skill names that mean the same skill, each copied exactly as listed.")]
    IReadOnlyList<string> Aliases);

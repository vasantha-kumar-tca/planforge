using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ReqMapper.Agents.Agents.BlueprintAdvisor;

/// <summary>What the model writes in a blueprint discussion: an answer and proposed changes. Unverified.</summary>
/// <param name="Answer">A plain-text answer to the reviewer's message.</param>
/// <param name="Changes">The changes proposed to layers; empty when none is asked for.</param>
internal sealed record BlueprintAdviceProposal(
    [property: JsonRequired, Description("A plain-text answer to the person's message, about 800 characters, no markdown.")]
    string Answer,
    [property: JsonRequired, Description("Changes to proposed layers, only when asked for or argued for. An empty list when none.")]
    IReadOnlyList<BlueprintAdviceProposalItem> Changes);

/// <summary>One change, as the model wrote it.</summary>
/// <param name="Layer">The layer to change.</param>
/// <param name="Technology">The technology proposed for the layer.</param>
/// <param name="SkillName">The skill a person needs for it.</param>
/// <param name="Reason">One sentence on why.</param>
internal sealed record BlueprintAdviceProposalItem(
    [property: JsonRequired, Description("The name of a layer of the blueprint.")]
    string Layer,
    [property: JsonRequired, Description("The technology proposed for the layer.")]
    string Technology,
    [property: JsonRequired, Description("The skill a person needs for it; a name from the listed pool skills when one fits.")]
    string SkillName,
    [property: JsonRequired, Description("One plain sentence on why.")]
    string Reason);

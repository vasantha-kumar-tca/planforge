using System.ComponentModel;
using System.Text.Json.Serialization;

namespace PlanForge.Agents.Agents.SwapSuggester;

/// <summary>What the model proposes for a swap: alternative technologies. Unverified.</summary>
/// <param name="Suggestions">The alternatives, best first; empty when none fits.</param>
internal sealed record SwapProposal(
    [property: JsonRequired, Description("The alternative technologies for the layer, best first. An empty list when none fits.")]
    IReadOnlyList<SwapProposalItem> Suggestions);

/// <summary>One alternative, as the model wrote it.</summary>
/// <param name="Technology">The technology that could replace the current choice.</param>
/// <param name="SkillName">The skill a person needs for it.</param>
/// <param name="Reason">One sentence on why it could replace the current choice.</param>
internal sealed record SwapProposalItem(
    [property: JsonRequired, Description("A technology that could replace the current choice for this layer.")]
    string Technology,
    [property: JsonRequired, Description("The skill a person needs for it; a name from the listed pool skills when one fits.")]
    string SkillName,
    [property: JsonRequired, Description("One plain sentence on why it could replace the current choice.")]
    string Reason);

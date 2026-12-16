using System.ComponentModel;
using System.Text.Json.Serialization;

namespace PlanForge.Agents.ExternalTools;

/// <summary>A page the model cites, as it wrote it. Unverified: C# keeps it only when a tool returned the URL in the same step.</summary>
/// <param name="Url">The address of the page, copied exactly from a tool result.</param>
/// <param name="Title">The title of the page, as the tool result showed it.</param>
internal sealed record ProposedExternalReference(
    [property: JsonRequired, Description("The address of the page, copied exactly from a documentation tool result of this step.")]
    string Url,
    [property: JsonRequired, Description("The title of the page, at most 120 characters.")]
    string Title);

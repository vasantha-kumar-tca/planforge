using System.ComponentModel;
using System.Text.Json.Serialization;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Agents.RequirementsAnalyst;

/// <summary>What the Requirements Analyst proposes for one chunk. Unverified: no ID, no location, no checked quote.</summary>
/// <param name="Capabilities">What the solution must offer; empty when the chunk states none.</param>
/// <param name="Technologies">The technologies the chunk names; empty when it names none.</param>
internal sealed record ChunkAnalysis(
    [property: JsonRequired, Description("What the solution must do or offer. An empty list when the passage states no capability.")]
    IReadOnlyList<CapabilityFinding> Capabilities,
    [property: JsonRequired, Description("Technologies the passage names for the solution. An empty list when it names none.")]
    IReadOnlyList<TechnologyFinding> Technologies);

/// <summary>One capability as the model wrote it, or as kept after its quotes were verified.</summary>
/// <param name="Name">A short noun phrase for the capability.</param>
/// <param name="Statement">One sentence that restates the requirement.</param>
/// <param name="Quotes">Passages copied from the chunk that support it.</param>
internal sealed record CapabilityFinding(
    [property: JsonRequired, Description("A short noun phrase for the capability.")]
    string Name,
    [property: JsonRequired, Description("One sentence that restates the requirement in your own words.")]
    string Statement,
    [property: JsonRequired, Description("Passages copied word for word from the chunk that support the capability.")]
    IReadOnlyList<string> Quotes);

/// <summary>One technology as the model wrote it, or as kept after its quotes were verified.</summary>
/// <param name="Technology">The name as the document writes it.</param>
/// <param name="Stance">Whether the chunk mandates the technology or only prefers it.</param>
/// <param name="Statement">One sentence that says why the technology is named.</param>
/// <param name="Quotes">Passages copied from the chunk that support it.</param>
internal sealed record TechnologyFinding(
    [property: JsonRequired, Description("The technology's name as the document writes it.")]
    string Technology,
    [property: JsonRequired, JsonConverter(typeof(JsonStringEnumConverter<TechnologyStance>)),
        Description("Mandated when the passage makes it a condition (contract, client standard, existing system); Preferred when it only states a preference.")]
    TechnologyStance Stance,
    [property: JsonRequired, Description("One sentence that says why the technology is named.")]
    string Statement,
    [property: JsonRequired, Description("Passages copied word for word from the chunk that support the finding.")]
    IReadOnlyList<string> Quotes);

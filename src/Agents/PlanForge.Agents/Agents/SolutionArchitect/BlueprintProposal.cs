using System.ComponentModel;
using System.Text.Json.Serialization;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Agents.SolutionArchitect;

/// <summary>What the Solution Architect proposes. Unverified: it carries no origin, no count and no checked evidence.</summary>
/// <param name="Choices">One technology per layer.</param>
internal sealed record BlueprintProposal(
    [property: JsonRequired, Description("One technology per layer of the solution. Between 1 and 12 choices, each layer at most once.")]
    IReadOnlyList<ProposedChoice> Choices);

/// <summary>One technology for one layer, as the model wrote it.</summary>
/// <param name="Layer">The layer, for example Hosting or Database.</param>
/// <param name="Technology">The technology for the layer.</param>
/// <param name="SkillName">The skill a person needs to build with it.</param>
/// <param name="TechnologyRef">The reference (T1, T2, ...) of the listed technology this choice is, or null for a technology the documents do not name.</param>
/// <param name="Rationale">One short line explaining the choice.</param>
/// <param name="EvidenceIds">Numbers of the listed passages that back the choice; empty when none apply.</param>
/// <param name="ExternalReferences">Pages of the documentation tools the model cites for the choice; empty when none. C# keeps only those a tool returned in the same step.</param>
internal sealed record ProposedChoice(
    [property: JsonRequired, Description("The layer of the solution, for example Hosting or Database. Each layer appears once.")]
    string Layer,
    [property: JsonRequired, Description("The technology chosen for the layer.")]
    string Technology,
    [property: JsonRequired, Description("The skill a person needs to build with it, at most 100 characters, for example Azure or PostgreSQL.")]
    string SkillName,
    [property: JsonRequired, Description("The reference such as T1 of the listed technology this choice is. null when the technology is not in the list.")]
    string? TechnologyRef,
    [property: JsonRequired, Description("One short line explaining why this technology fits.")]
    string Rationale,
    [property: JsonRequired, Description("Numbers of the listed passages that back this choice. An empty list when none apply.")]
    IReadOnlyList<int> EvidenceIds,
    [property: JsonRequired, Description("Documentation pages that back this choice, copied from a documentation tool result of this step. An empty list when you used no documentation tool or no page applies. At most 3.")]
    IReadOnlyList<ProposedExternalReference> ExternalReferences);

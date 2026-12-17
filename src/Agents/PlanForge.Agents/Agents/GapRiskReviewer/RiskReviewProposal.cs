using System.ComponentModel;
using System.Text.Json.Serialization;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Agents.GapRiskReviewer;

/// <summary>What the Gap and Risk Reviewer answers: a narrative per finding. Unverified: C# checks every item.</summary>
/// <param name="Narratives">One narrative per finding.</param>
internal sealed record RiskReviewProposal(
    [property: JsonRequired, Description("One narrative for every finding in the findings block.")]
    IReadOnlyList<ProposedNarrative> Narratives);

/// <summary>One narrative, as the model wrote it.</summary>
/// <param name="FindingId">The finding explained, for example R1.</param>
/// <param name="Text">One or two plain sentences. No numbers except finding, task, story and epic ids.</param>
/// <param name="Recommendation">Hire or Upskill for an unassignable task with a recommendable reason, otherwise null.</param>
/// <param name="MemberId">For Upskill, a memberId from that finding's upskillCandidates; otherwise null.</param>
/// <param name="ExternalReferences">Pages of the documentation tools the model cites for the narrative; empty when none. C# keeps only those a tool returned in the same step.</param>
internal sealed record ProposedNarrative(
    [property: JsonRequired, Description("The id of the finding explained, for example R1.")]
    string FindingId,
    [property: JsonRequired, Description("One or two plain sentences. Write no number except finding, task, story and epic ids.")]
    string Text,
    [property: JsonRequired, Description("Hire or Upskill for a finding in unassignable whose reason is NoQualifiedMember or InsufficientCapacity. Null for every other finding.")]
    string? Recommendation,
    [property: JsonRequired, Description("For Upskill, the memberId of one of that finding's upskillCandidates, copied exactly. Null for Hire and for every other finding.")]
    string? MemberId,
    [property: JsonRequired, Description("Documentation pages that back this narrative, copied from a documentation tool result of this step. An empty list when you used no documentation tool or no page applies. A program keeps only the first ones, up to its configured limit.")]
    IReadOnlyList<ProposedExternalReference> ExternalReferences);

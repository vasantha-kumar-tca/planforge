using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ReqMapper.Agents.Agents.ResourceMatcher;

/// <summary>What the Resource Matcher answers: explanations of the allocation and suggested pins. Unverified: C# checks every item.</summary>
/// <param name="Explanations">Why tasks went to whom, or stayed unassigned.</param>
/// <param name="Suggestions">Changes that might improve the allocation; empty when there are none.</param>
internal sealed record AllocationCommentary(
    [property: JsonRequired, Description("One explanation per assigned or unassigned task of the allocation.")]
    IReadOnlyList<ProposedExplanation> Explanations,
    [property: JsonRequired, Description("Changes that might improve the allocation, each checked with check_allocation_adjustment. Empty when none.")]
    IReadOnlyList<ProposedSuggestion> Suggestions);

/// <summary>One explanation, as the model wrote it.</summary>
/// <param name="TaskId">The task explained, as listed in the plan.</param>
/// <param name="MemberId">The member the task is assigned to, as listed in the allocation, or null for an unassigned task.</param>
/// <param name="Text">One or two plain sentences. No numbers except task, story and epic ids.</param>
internal sealed record ProposedExplanation(
    [property: JsonRequired, Description("The id of the task explained, for example T3.")]
    string TaskId,
    [property: JsonRequired, Description("The memberId the task is assigned to, copied from the allocation, or null when the task is unassigned.")]
    string? MemberId,
    [property: JsonRequired, Description("One or two plain sentences. Write no number except task, story and epic ids.")]
    string Text);

/// <summary>One suggestion, as the model wrote it.</summary>
/// <param name="Pins">The tasks to give whole to named members.</param>
/// <param name="Reason">Why the change helps.</param>
internal sealed record ProposedSuggestion(
    [property: JsonRequired, Description("The tasks to give whole to a named member. Between one and the allowed number of pins.")]
    IReadOnlyList<ProposedPin> Pins,
    [property: JsonRequired, Description("One or two plain sentences on why the change helps. Write no number except task, story and epic ids.")]
    string Reason);

/// <summary>One pin of a suggestion, as the model wrote it.</summary>
/// <param name="TaskId">The task to give away.</param>
/// <param name="MemberId">The member who should do it, as listed in the members block.</param>
internal sealed record ProposedPin(
    [property: JsonRequired, Description("The id of the task to give away, for example T3.")]
    string TaskId,
    [property: JsonRequired, Description("The memberId of the member who should do the task, copied from the members block.")]
    string MemberId);

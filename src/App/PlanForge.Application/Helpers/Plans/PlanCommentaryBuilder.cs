using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// Turns the stored review of a plan version into the commentary response. Nothing is checked or recomputed here:
/// the verifier and the suggestion checker already did that before the review was stored. Names are looked up now,
/// and the read-only skill-grouping note for unassigned tasks is computed from the current Suggested groups.
/// </summary>
public static class PlanCommentaryBuilder
{
    public static PlanCommentaryResponse Build(
        Guid versionId,
        AllocationReview? review,
        PlanContent content,
        IReadOnlyList<SkillAliasGroup> groups,
        IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(names);

        if (review is null)
        {
            return new PlanCommentaryResponse(versionId, nameof(PlanCommentaryStatus.NotRequested), [], [], []);
        }

        IReadOnlyDictionary<string, string> hints = SkillGroupingHintBuilder.Hints(content, groups);

        return new PlanCommentaryResponse(
            versionId,
            nameof(PlanCommentaryStatus.Ready),
            [
                .. review.Explanations.Select(explanation => new CommentaryExplanationResponse(
                    explanation.TaskId,
                    explanation.MemberId?.Value,
                    PlanMemberNames.Of(explanation.MemberId?.Value, names),
                    explanation.Text,
                    explanation.MemberId is null ? hints.GetValueOrDefault(explanation.TaskId) : null)),
            ],
            [.. review.Accepted.Select(accepted => Suggestion(accepted, names))],
            [.. review.Rejected.Select(rejected => Rejected(rejected, names))]);
    }

    private static AllocationSuggestionResponse Suggestion(AcceptedSuggestion accepted, IReadOnlyDictionary<Guid, string> names) =>
        new(
            accepted.SuggestionId,
            accepted.Change.Reason,
            Pins(accepted.Change, names),
            [
                .. accepted.HoursChanges.Select(change => new MemberHoursChangeResponse(
                    change.MemberId.Value, PlanMemberNames.Of(change.MemberId.Value, names), change.FromHours, change.ToHours)),
            ],
            accepted.NewlyAssignedTaskIds,
            [
                .. accepted.MovedTasks.Select(moved => new MovedTaskResponse(
                    moved.TaskId, moved.NewMemberId.Value, PlanMemberNames.Of(moved.NewMemberId.Value, names))),
            ]);

    private static RejectedSuggestionResponse Rejected(RejectedSuggestion rejected, IReadOnlyDictionary<Guid, string> names) =>
        new(rejected.Change.Reason, rejected.Reason.ToString(), rejected.AffectedTaskId, Pins(rejected.Change, names));

    private static List<SuggestedPinResponse> Pins(SuggestedChange change, IReadOnlyDictionary<Guid, string> names) =>
        [.. change.Pins.Select(pin => new SuggestedPinResponse(pin.TaskId, pin.MemberId.Value, PlanMemberNames.Of(pin.MemberId.Value, names)))];
}

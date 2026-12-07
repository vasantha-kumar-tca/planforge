using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.ResourceMatcher;

namespace ReqMapper.Agents.Allocation;

/// <summary>
/// The library's implementation of <see cref="IAllocationReviewer"/> (Facade): asks the <see cref="AgentNames.ResourceMatcher"/>
/// agent to explain the allocation and suggest pins, keeps only the explanations <see cref="AllocationCommentaryVerifier"/>
/// accepts, and re-runs every suggestion through <see cref="AllocationSuggestionChecker"/>. The model proposes; this
/// code decides. A rejected suggestion keeps its reason and the model is not asked again. A malformed suggestion (no pins,
/// too many, a task pinned twice, a bad member id, or text with a number) never reaches the checker: it is dropped without
/// a reason and only the count is logged.
/// </summary>
public sealed partial class AllocationReviewer : IAllocationReviewer
{
    private readonly AgentChatClientResolver _resolver;
    private readonly ResourceMatcherStep _step;
    private readonly AllocationSuggestionChecker _checker;
    private readonly ILogger<AllocationReviewer> _logger;

    internal AllocationReviewer(
        AgentChatClientResolver resolver,
        ResourceMatcherStep step,
        AllocationSuggestionChecker checker,
        ILogger<AllocationReviewer> logger)
    {
        _resolver = resolver;
        _step = step;
        _checker = checker;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A model failure, including an endpoint timeout (a <see cref="TaskCanceledException"/> the caller did not ask for),
    /// is <see cref="AllocationReviewOutcome.LlmUnavailable"/>. Only the caller's own cancellation propagates.
    /// </remarks>
    public async Task<AllocationReviewResult> ReviewAsync(AllocationReviewRequest request, IAgentTextSink? textSink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Input.Tasks.Count == 0)
        {
            return new AllocationReviewResult(AllocationReviewOutcome.Completed, new AllocationReview([], [], []));
        }

        IChatClient? client = _resolver.Resolve(AgentNames.ResourceMatcher);
        if (client is null)
        {
            return Failed(AllocationReviewOutcome.LlmNotConfigured);
        }

        AgentStepResult<AllocationCommentary> result;
        try
        {
            result = await _step.ReviewAsync(client, request, textSink, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);
            return Failed(AllocationReviewOutcome.LlmUnavailable);
        }

        return result.Output is { } commentary ? Verify(commentary, request) : Failed(AllocationReviewOutcome.InvalidModelResponse);
    }

    private AllocationReviewResult Verify(AllocationCommentary commentary, AllocationReviewRequest request)
    {
        IReadOnlyList<AllocationExplanation> explanations = AllocationCommentaryVerifier.Verify(commentary.Explanations, request);
        if (explanations.Count == 0)
        {
            return Failed(AllocationReviewOutcome.InvalidModelResponse);
        }

        (List<AcceptedSuggestion> accepted, List<RejectedSuggestion> rejected) = CheckSuggestions(commentary.Suggestions, request);

        return new AllocationReviewResult(AllocationReviewOutcome.Completed, new AllocationReview(explanations, accepted, rejected));
    }

    private (List<AcceptedSuggestion> Accepted, List<RejectedSuggestion> Rejected) CheckSuggestions(
        IReadOnlyList<ProposedSuggestion> proposed, AllocationReviewRequest request)
    {
        HashSet<string> knownIds = AllocationCommentaryVerifier.KnownIds(request);
        HashSet<string> seen = [];
        List<AcceptedSuggestion> accepted = [];
        List<RejectedSuggestion> rejected = [];

        List<SuggestedChange> wellFormed = [.. proposed.Select(suggestion => ToChange(suggestion, knownIds)).OfType<SuggestedChange>()];
        if (wellFormed.Count < proposed.Count)
        {
            LogMalformedSuggestionsDropped(proposed.Count - wellFormed.Count);
        }

        IEnumerable<SuggestedChange> changes = wellFormed
            .Where(change => seen.Add(PinKey(change)))
            .Take(AllocationReviewLimits.MaxSuggestions);

        foreach (SuggestedChange change in changes)
        {
            SuggestionCheck check = _checker.Check(request.Input, request.Allocation, change.Pins);

            if (check is { Accepted: true })
            {
                accepted.Add(new AcceptedSuggestion($"SG{accepted.Count + 1}", change, check.HoursChanges, check.NewlyAssignedTaskIds, check.MovedTasks));
            }
            else if (check.Reason is { } reason)
            {
                rejected.Add(new RejectedSuggestion(change, reason, check.AffectedTaskId));
            }
        }

        return (accepted, rejected);
    }

    /// <summary>
    /// The suggestion as a change, or <see langword="null"/> when it is malformed (no pins, too many, a task twice, a bad id
    /// or text). A malformed suggestion is dropped, not listed as rejected: it never reached the allocator, so it has no
    /// C# reason to show. Only the number dropped is logged.
    /// </summary>
    private static SuggestedChange? ToChange(ProposedSuggestion suggestion, HashSet<string> knownIds)
    {
        bool pinsUsable = suggestion.Pins.Count is > 0 and <= AllocationReviewLimits.MaxPinsPerSuggestion
            && suggestion.Pins.All(pin => pin.TaskId is not null)
            && suggestion.Pins.Select(pin => TaskIdNormaliser.Normalise(pin.TaskId)).Distinct(StringComparer.Ordinal).Count() == suggestion.Pins.Count;
        if (!pinsUsable || !AllocationCommentaryVerifier.IsAcceptableText(suggestion.Reason, knownIds))
        {
            return null;
        }

        List<TaskPin> pins = [];
        foreach (ProposedPin pin in suggestion.Pins)
        {
            if (string.IsNullOrWhiteSpace(pin.TaskId) || !Guid.TryParse(pin.MemberId, out Guid memberId))
            {
                return null;
            }

            pins.Add(new TaskPin(TaskIdNormaliser.Normalise(pin.TaskId), new MemberId(memberId)));
        }

        return new SuggestedChange(pins, suggestion.Reason);
    }

    private static string PinKey(SuggestedChange change) =>
        string.Join('|', change.Pins.OrderBy(pin => pin.TaskId, StringComparer.Ordinal).Select(pin => $"{pin.TaskId}:{pin.MemberId.Value:D}"));

    private static AllocationReviewResult Failed(AllocationReviewOutcome outcome) => new(outcome, null);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for the allocation review failed.")]
    private partial void LogModelFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dropped {DroppedCount} malformed suggestion(s) from the allocation review (no usable pins, bad id or bad text).")]
    private partial void LogMalformedSuggestionsDropped(int droppedCount);
}

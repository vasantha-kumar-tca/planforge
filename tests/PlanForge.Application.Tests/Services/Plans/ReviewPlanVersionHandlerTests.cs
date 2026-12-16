using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Contracts.Services.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Services.Plans;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;
using MemberId = PlanForge.Agents.Abstractions.Matching.MemberId;

namespace PlanForge.Application.Tests.Services.Plans;

public sealed class ReviewPlanVersionHandlerTests
{
    private static readonly MemberId _asha = new(PlanVersionBuilder.MemberId);

    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IAllocationReviewer _reviewer = Substitute.For<IAllocationReviewer>();
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly ISkillAliasGroupRepository _aliases = Substitute.For<ISkillAliasGroupRepository>();
    private readonly ICommentaryTextPublisher _textPublisher = Substitute.For<ICommentaryTextPublisher>();
    private readonly StoredPlanVersion _stored = PlanVersionBuilder.First();
    private readonly ReviewPlanVersionHandler _handler;

    public ReviewPlanVersionHandlerTests()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored);
        _plans.TrySetCommentaryAsync(default, default, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(true);
        _aliases.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _handler = new ReviewPlanVersionHandler(_plans, _reviewer, _textPublisher, new PlanVersionPresenter(_members, _aliases, _plans, FakePlanningRunScopes.Empty(), PlanRiskFinderBuilder.Create()));
    }

    [Fact]
    public async Task A_version_without_commentary_is_reviewed_with_its_hierarchy_allocation_and_pins_and_the_review_is_stored()
    {
        StoredPlanVersion pinned = PlanVersionBuilder.WithPins(_stored, ("T3", PlanVersionBuilder.MemberId));
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(pinned);
        AllocationReviewRequest? seen = null;
        _reviewer.ReviewAsync(Arg.Do<AllocationReviewRequest>(request => seen = request), Arg.Any<IAgentTextSink?>(), Arg.Any<CancellationToken>())
            .Returns(new AllocationReviewResult(AllocationReviewOutcome.Completed, Review()));
        TeamMember asha = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([asha]);

        Result<PlanCommentaryResponse> result = await ReviewAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.VersionId.ShouldBe(_stored.Version.Id.Value);
        result.Value.Status.ShouldBe("Ready");
        result.Value.Explanations.ShouldHaveSingleItem().ShouldBe(new CommentaryExplanationResponse("T1", _asha.Value, null, "Asha knows C#."));
        seen.ShouldNotBeNull().Epics.ShouldBe(_stored.Content.Epics);
        seen.Stories.ShouldBe(_stored.Content.Stories);
        seen.Allocation.ShouldBe(_stored.Content.Allocation);
        seen.Input.Tasks.ShouldBe(_stored.Content.Tasks);
        seen.Input.Pins.ShouldHaveSingleItem().TaskId.ShouldBe("T3");
        await _plans.Received(1).TrySetCommentaryAsync(
            _stored.Version.ProjectId, _stored.Version.Id, Arg.Any<AllocationReview>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_draft_text_the_matcher_writes_is_published_for_the_version_and_not_stored()
    {
        _reviewer.ReviewAsync(Arg.Any<AllocationReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await call.ArgAt<IAgentTextSink>(1).WriteAsync(new AgentTextUpdate("ResourceMatcher", 1, 2, "Asha knows C#."), TestContext.Current.CancellationToken);
                return new AllocationReviewResult(AllocationReviewOutcome.Completed, Review());
            });

        await ReviewAsync();

        _textPublisher.Received(1).Publish(_stored.Version.Id, new AgentTextResponse(string.Empty, "ResourceMatcher", 1, 2, "Asha knows C#."));
        await _plans.Received(1).TrySetCommentaryAsync(
            _stored.Version.ProjectId, _stored.Version.Id, Arg.Any<AllocationReview>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Suggestions_and_rejections_carry_names_and_a_deleted_member_has_none()
    {
        TeamMember asha = MemberBuilder.Valid("Asha");
        var ashaId = new MemberId(asha.Id.Value);
        var former = new MemberId(Guid.NewGuid());
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([asha]);
        var review = new AllocationReview(
            [],
            [
                new AcceptedSuggestion(
                    "SG1",
                    new SuggestedChange([new TaskPin("T3", ashaId)], "Asha has room."),
                    [new MemberHoursChange(ashaId, 20m, 25m)],
                    ["T3"],
                    [new MovedTask("T1", former)]),
            ],
            [new RejectedSuggestion(new SuggestedChange([new TaskPin("T2", former)], "Try it."), RejectionReason.WouldUnassignOtherTask, "T1")]);
        _reviewer.ReviewAsync(Arg.Any<AllocationReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<CancellationToken>())
            .Returns(new AllocationReviewResult(AllocationReviewOutcome.Completed, review));

        Result<PlanCommentaryResponse> result = await ReviewAsync();

        AllocationSuggestionResponse suggestion = result.Value.Suggestions.ShouldHaveSingleItem();
        suggestion.SuggestionId.ShouldBe("SG1");
        suggestion.Pins.ShouldHaveSingleItem().ShouldBe(new SuggestedPinResponse("T3", ashaId.Value, "Asha"));
        suggestion.HoursChanges.ShouldHaveSingleItem().ShouldBe(new MemberHoursChangeResponse(ashaId.Value, "Asha", 20m, 25m));
        suggestion.NewlyAssignedTaskIds.ShouldBe(["T3"]);
        suggestion.MovedTasks.ShouldHaveSingleItem().ShouldBe(new MovedTaskResponse("T1", former.Value, null));
        RejectedSuggestionResponse rejected = result.Value.Rejected.ShouldHaveSingleItem();
        rejected.RejectionReason.ShouldBe("WouldUnassignOtherTask");
        rejected.AffectedTaskId.ShouldBe("T1");
        rejected.Pins.ShouldHaveSingleItem().ShouldBe(new SuggestedPinResponse("T2", former.Value, null));
    }

    [Fact]
    public async Task Stored_commentary_is_returned_without_calling_the_model()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored with { Commentary = Review() });

        Result<PlanCommentaryResponse> result = await ReviewAsync();

        result.Value.Status.ShouldBe("Ready");
        result.Value.Explanations.ShouldHaveSingleItem();
        await _reviewer.DidNotReceiveWithAnyArgs().ReviewAsync(default!, default, TestContext.Current.CancellationToken);
        await _plans.DidNotReceiveWithAnyArgs().TrySetCommentaryAsync(default, default, default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(AllocationReviewOutcome.LlmNotConfigured, "Plans.CommentaryLlmNotConfigured")]
    [InlineData(AllocationReviewOutcome.LlmUnavailable, "Plans.CommentaryLlmUnavailable")]
    [InlineData(AllocationReviewOutcome.InvalidModelResponse, "Plans.CommentaryInvalid")]
    public async Task A_review_that_did_not_complete_is_an_unavailable_error_and_stores_nothing(AllocationReviewOutcome outcome, string code)
    {
        _reviewer.ReviewAsync(Arg.Any<AllocationReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<CancellationToken>())
            .Returns(new AllocationReviewResult(outcome, null));

        Result<PlanCommentaryResponse> result = await ReviewAsync();

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(ErrorType.Unavailable);
        await _plans.DidNotReceiveWithAnyArgs().TrySetCommentaryAsync(default, default, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_completed_outcome_without_a_review_is_an_invalid_answer()
    {
        _reviewer.ReviewAsync(Arg.Any<AllocationReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<CancellationToken>())
            .Returns(new AllocationReviewResult(AllocationReviewOutcome.Completed, null));

        Result<PlanCommentaryResponse> result = await ReviewAsync();

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.CommentaryInvalid);
    }

    [Fact]
    public async Task Losing_the_race_returns_the_review_that_was_stored_first()
    {
        AllocationReview first = new([new AllocationExplanation("T1", _asha, "First writer.")], [], []);
        _reviewer.ReviewAsync(Arg.Any<AllocationReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<CancellationToken>())
            .Returns(new AllocationReviewResult(AllocationReviewOutcome.Completed, Review()));
        _plans.TrySetCommentaryAsync(default, default, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(false);
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>())
            .Returns(_stored, _stored with { Commentary = first });

        Result<PlanCommentaryResponse> result = await ReviewAsync();

        result.Value.Explanations.ShouldHaveSingleItem().Text.ShouldBe("First writer.");
    }

    [Fact]
    public async Task An_unknown_version_is_not_found()
    {
        Result<PlanCommentaryResponse> result = await _handler.HandleAsync(
            new ReviewPlanVersionCommand(_stored.Version.ProjectId.Value, Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
        await _reviewer.DidNotReceiveWithAnyArgs().ReviewAsync(default!, default, TestContext.Current.CancellationToken);
    }

    private static AllocationReview Review() => new([new AllocationExplanation("T1", _asha, "Asha knows C#.")], [], []);

    private Task<Result<PlanCommentaryResponse>> ReviewAsync() => _handler.HandleAsync(
        new ReviewPlanVersionCommand(_stored.Version.ProjectId.Value, _stored.Version.Id.Value), TestContext.Current.CancellationToken);
}

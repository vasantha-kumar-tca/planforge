using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Services.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Plans;

public sealed class ReviewPlanRisksHandlerTests
{
    private static readonly OverloadFinding _overload = new("R1", new MemberId(PlanVersionBuilder.MemberId), 95m, 100m);
    private static readonly RiskFindings _findings = new([], [_overload], [], []);
    private static readonly RiskReview _review = new([new RiskNarrative("R1", "Asha is nearly full.", null, null)]);

    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly IRiskReviewer _reviewer = Substitute.For<IRiskReviewer>();
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly ISkillAliasGroupRepository _aliases = Substitute.For<ISkillAliasGroupRepository>();
    private readonly IPlanRiskAnalyzer _analyzer = Substitute.For<IPlanRiskAnalyzer>();
    private readonly StoredPlanVersion _stored = PlanVersionBuilder.First();
    private readonly RecordingLogger<ReviewPlanRisksHandler> _logger = new();
    private readonly ReviewPlanRisksHandler _handler;

    public ReviewPlanRisksHandlerTests()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>()).Returns(_stored);
        AnyStore(_plans).Returns(true);
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _aliases.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        GivenFindings(_findings);
        PlanRiskFinder finder = PlanRiskFinderBuilder.Create(_analyzer);
        _handler = new ReviewPlanRisksHandler(_plans, _reviewer, finder, new PlanVersionPresenter(_members, _aliases, _plans, FakePlanningRunScopes.Empty(), finder), _logger);
    }

    [Fact]
    public async Task A_version_without_a_review_is_reviewed_and_the_review_is_stored()
    {
        GivenReview(new RiskReviewResult(RiskReviewOutcome.Completed, _review));

        Result<PlanRisksResponse> result = await ReviewAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ReviewStatus.ShouldBe("Ready");
        result.Value.Overloaded.ShouldHaveSingleItem().Narrative.ShouldBe("Asha is nearly full.");
        await _plans.Received(1).TrySetRiskReviewAsync(
            _stored.Version.ProjectId, _stored.Version.Id, _review,
            Arg.Is<PlanContent>(content => content.RiskPolicy == PlanRiskFinderBuilder.Policy), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_on_demand_review_shows_no_live_text_or_external_calls()
    {
        GivenReview(new RiskReviewResult(RiskReviewOutcome.Completed, _review));

        await ReviewAsync();

        await _reviewer.Received(1).ReviewAsync(Arg.Any<RiskReviewRequest>(), null, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_review_made_without_its_external_tools_is_stored_and_only_logged()
    {
        GivenReview(new RiskReviewResult(RiskReviewOutcome.Completed, _review) { ExternalToolsUnavailable = true });

        Result<PlanRisksResponse> result = await ReviewAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ReviewStatus.ShouldBe("Ready");
        _logger.Entries.ShouldHaveSingleItem().Message.ShouldContain("external tools");
    }

    [Fact]
    public async Task The_review_is_asked_for_and_stored_with_the_policy_the_version_is_read_with_now()
    {
        GivenReview(new RiskReviewResult(RiskReviewOutcome.Completed, _review));

        await ReviewAsync();

        _analyzer.Received().Analyse(Arg.Is<RiskAnalysisRequest>(request => request.Policy == PlanRiskFinderBuilder.Policy));
    }

    [Fact]
    public async Task A_version_keeps_the_policy_its_review_was_stored_with_after_the_configuration_changes()
    {
        GivenReview(new RiskReviewResult(RiskReviewOutcome.Completed, _review));
        PlanContent? storedContent = null;
        AnyStore(_plans).Returns(call =>
        {
            storedContent = call.Arg<PlanContent>();
            return true;
        });
        await ReviewAsync();
        RiskPolicy changed = new(50m, 2);
        IPlanRiskAnalyzer analyzerAfterChange = PlanRiskFinderBuilder.AnalyzerFinding(_findings);
        PlanRiskFinder finderAfterChange = PlanRiskFinderBuilder.Create(analyzerAfterChange, changed);
        var presenter = new PlanVersionPresenter(_members, _aliases, _plans, FakePlanningRunScopes.Empty(), finderAfterChange);

        PlanRisksResponse response = await presenter.ViewRisksAsync(
            _stored with { Content = storedContent.ShouldNotBeNull(), RiskReview = _review }, TestContext.Current.CancellationToken);

        response.Policy.ShouldBe(new RiskPolicyResponse(95m, 3));
        analyzerAfterChange.Received().Analyse(Arg.Is<RiskAnalysisRequest>(request => request.Policy == PlanRiskFinderBuilder.Policy));
        analyzerAfterChange.DidNotReceive().Analyse(Arg.Is<RiskAnalysisRequest>(request => request.Policy == changed));
    }

    [Fact]
    public async Task A_stored_review_is_returned_without_calling_the_model()
    {
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>())
            .Returns(_stored with { RiskReview = _review });

        Result<PlanRisksResponse> result = await ReviewAsync();

        result.Value.Overloaded.ShouldHaveSingleItem().Narrative.ShouldBe("Asha is nearly full.");
        await _reviewer.DidNotReceive().ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>());
        await AnyStore(_plans.DidNotReceive());
    }

    [Fact]
    public async Task A_version_without_findings_is_ready_with_no_model_call()
    {
        GivenFindings(PlanRiskFinderBuilder.NoFindings);

        Result<PlanRisksResponse> result = await ReviewAsync();

        result.Value.ReviewStatus.ShouldBe("Ready");
        result.Value.Summary.ShouldBe(new RiskSummaryResponse(0, 0, 0, 0));
        await _reviewer.DidNotReceive().ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(RiskReviewOutcome.LlmNotConfigured, "Plans.RiskReviewLlmNotConfigured")]
    [InlineData(RiskReviewOutcome.LlmUnavailable, "Plans.RiskReviewLlmUnavailable")]
    [InlineData(RiskReviewOutcome.InvalidModelResponse, "Plans.RiskReviewInvalid")]
    public async Task A_reviewer_that_cannot_answer_is_unavailable_and_nothing_is_stored(RiskReviewOutcome outcome, string code)
    {
        GivenReview(new RiskReviewResult(outcome, null));

        Result<PlanRisksResponse> result = await ReviewAsync();

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.Unavailable);
        error.Code.ShouldBe(code);
        await AnyStore(_plans.DidNotReceive());
    }

    [Fact]
    public async Task A_lost_race_returns_the_review_that_was_stored_first()
    {
        GivenReview(new RiskReviewResult(RiskReviewOutcome.Completed, _review));
        RiskReview first = new([new RiskNarrative("R1", "Stored first.", null, null)]);
        AnyStore(_plans).Returns(false);
        _plans.FindAsync(_stored.Version.ProjectId, _stored.Version.Id, Arg.Any<CancellationToken>())
            .Returns(_stored, _stored with { RiskReview = first });

        Result<PlanRisksResponse> result = await ReviewAsync();

        result.Value.Overloaded.ShouldHaveSingleItem().Narrative.ShouldBe("Stored first.");
    }

    [Fact]
    public async Task A_version_the_project_does_not_have_is_not_found()
    {
        Result<PlanRisksResponse> result = await _handler.HandleAsync(
            new ReviewPlanRisksCommand(Guid.NewGuid(), Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.VersionNotFound);
    }

    private static Task<bool> AnyStore(IPlanVersionRepository plans) => plans.TrySetRiskReviewAsync(
        Arg.Any<ProjectId>(), Arg.Any<PlanVersionId>(), Arg.Any<RiskReview>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());

    private void GivenFindings(RiskFindings findings) =>
        _analyzer.Analyse(Arg.Any<RiskAnalysisRequest>()).Returns(findings);

    private void GivenReview(RiskReviewResult result) =>
        _reviewer.ReviewAsync(Arg.Any<RiskReviewRequest>(), Arg.Any<IAgentTextSink?>(), Arg.Any<IExternalToolCallSink?>(), Arg.Any<CancellationToken>()).Returns(result);

    private Task<Result<PlanRisksResponse>> ReviewAsync() =>
        _handler.HandleAsync(new ReviewPlanRisksCommand(_stored.Version.ProjectId.Value, _stored.Version.Id.Value), TestContext.Current.CancellationToken);
}

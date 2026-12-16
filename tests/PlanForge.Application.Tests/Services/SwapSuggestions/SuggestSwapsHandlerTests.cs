using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.SwapSuggestions;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.SwapSuggestions;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Models.SwapSuggestions;
using PlanForge.Application.Services.SwapSuggestions;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;
using SwapSuggestionResult = PlanForge.Agents.Abstractions.SwapSuggestions.SwapSuggestions;

namespace PlanForge.Application.Tests.Services.SwapSuggestions;

public sealed class SuggestSwapsHandlerTests
{
    private const int MaxTurns = 3;
    private const int MaxMessageCharacters = 40;

    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly ISwapSuggester _suggester = Substitute.For<ISwapSuggester>();
    private readonly ProjectId _projectId = ProjectId.New();
    private SwapSuggestionRequest? _sent;

    public SuggestSwapsHandlerTests()
    {
        _suggester.SuggestAsync(Arg.Do<SwapSuggestionRequest>(request => _sent = request), Arg.Any<CancellationToken>())
            .Returns(new SwapSuggestionResult(
                SwapSuggestionOutcome.Completed,
                [new SuggestedSwap("Go", "Go", "Small services.", 2), new SuggestedSwap("Rust", "Rust", "Fast.", 0)]));
    }

    [Fact]
    public async Task Alternatives_come_back_with_the_pool_counts_and_the_remaining_turns()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "Something lighter");

        result.Value.Suggestions.ShouldBe([new SwapSuggestionResponse("Go", "Go", "Small services.", 2), new SwapSuggestionResponse("Rust", "Rust", "Fast.", 0)]);
        result.Value.RemainingTurns.ShouldBe(MaxTurns - 1);
        result.Value.MaxMessageCharacters.ShouldBe(MaxMessageCharacters);
    }

    [Fact]
    public async Task The_agent_gets_the_layer_the_other_choices_and_only_the_mandated_technologies()
    {
        PlanningRun run = GivenRunAwaitingReview();

        await HandleAsync(run, " backend ", "  Something lighter  ");

        _sent.ShouldNotBeNull();
        _sent.Layer.ShouldBe("Backend");
        _sent.CurrentTechnology.ShouldBe("ASP.NET Core");
        _sent.CurrentSkillName.ShouldBe("C#");
        _sent.OtherChoices.ShouldBe([new BlueprintLayerChoice("Database", "PostgreSQL"), new BlueprintLayerChoice("Frontend", "Angular")]);
        _sent.MandatedTechnologies.ShouldBe(["PostgreSQL"]);
        _sent.Message.ShouldBe("Something lighter");
        _sent.EarlierTurns.ShouldBeEmpty();
    }

    [Fact]
    public async Task Earlier_turns_are_replayed_trimmed_and_the_remaining_turns_shrink()
    {
        PlanningRun run = GivenRunAwaitingReview();
        SwapChatTurnInput earlier = new(" first ", [new SwapAlternativeInput(" Go ", " Go ", " Small. ")]);

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "Another", earlier);

        _sent.ShouldNotBeNull();
        SwapChatTurn turn = _sent.EarlierTurns.ShouldHaveSingleItem();
        turn.Message.ShouldBe("first");
        turn.Suggestions.ShouldHaveSingleItem().ShouldBe(new SwapAlternative("Go", "Go", "Small."));
        result.Value.RemainingTurns.ShouldBe(MaxTurns - 2);
    }

    [Fact]
    public async Task An_empty_message_is_allowed()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", string.Empty);

        result.IsSuccess.ShouldBeTrue();
        _sent.ShouldNotBeNull().Message.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_message_of_exactly_the_limit_is_accepted()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", new string('a', MaxMessageCharacters));

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_message_over_the_limit_is_rejected_without_asking_the_model()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", new string('a', MaxMessageCharacters + 1));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SwapSuggestions.MessageTooLong");
        error.Type.ShouldBe(ErrorType.Validation);
        await NoModelCallAsync();
    }

    [Fact]
    public async Task The_last_allowed_turn_is_accepted_and_leaves_none()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "last", Turns(MaxTurns - 1));

        result.Value.RemainingTurns.ShouldBe(0);
    }

    [Fact]
    public async Task A_conversation_at_the_turn_limit_cannot_ask_again()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "one more", Turns(MaxTurns));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SwapSuggestions.TooManyTurns");
        error.Type.ShouldBe(ErrorType.BadRequest);
        await NoModelCallAsync();
    }

    [Fact]
    public async Task An_earlier_message_over_the_limit_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();
        SwapChatTurnInput earlier = new(new string('a', MaxMessageCharacters + 1), []);

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok", earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SwapSuggestions.EarlierTurnInvalid");
        await NoModelCallAsync();
    }

    [Fact]
    public async Task An_earlier_turn_with_too_many_suggestions_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();
        SwapAlternativeInput alternative = new("Go", "Go", "Small.");
        SwapChatTurnInput earlier = new("first", [alternative, alternative, alternative, alternative]);

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok", earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SwapSuggestions.EarlierTurnInvalid");
    }

    [Theory]
    [InlineData("", "Go", "Small.")]
    [InlineData("Go", " ", "Small.")]
    [InlineData("Go", "Go", "")]
    public async Task An_earlier_suggestion_with_an_empty_field_is_rejected(string technology, string skillName, string reason)
    {
        PlanningRun run = GivenRunAwaitingReview();
        SwapChatTurnInput earlier = new("first", [new SwapAlternativeInput(technology, skillName, reason)]);

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok", earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SwapSuggestions.EarlierTurnInvalid");
    }

    [Theory]
    [InlineData(SwapSuggestionLimits.MaxNameLength + 1, 1, 1)]
    [InlineData(1, SwapSuggestionLimits.MaxNameLength + 1, 1)]
    [InlineData(1, 1, SwapSuggestionLimits.MaxReasonLength + 1)]
    public async Task An_earlier_suggestion_with_an_overlong_field_is_rejected(int technology, int skillName, int reason)
    {
        PlanningRun run = GivenRunAwaitingReview();
        SwapChatTurnInput earlier = new("first", [new SwapAlternativeInput(new string('a', technology), new string('a', skillName), new string('a', reason))]);

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok", earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SwapSuggestions.EarlierTurnInvalid");
    }

    [Fact]
    public async Task An_unknown_layer_is_a_bad_request()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Cache", "ok");

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Planning.UnknownBlueprintLayer");
        await NoModelCallAsync();
    }

    [Fact]
    public async Task A_run_that_is_not_waiting_for_the_review_is_a_conflict()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotAwaitingReview);
        await NoModelCallAsync();
    }

    [Fact]
    public async Task A_run_without_a_stored_blueprint_has_no_blueprint_yet()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoBlueprintYet);
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result<SwapSuggestionsResponse> result = await Handler().HandleAsync(
            new SuggestSwapsCommand(_projectId.Value, Guid.NewGuid(), "Backend", "ok", []), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await NoModelCallAsync();
    }

    [Theory]
    [InlineData(SwapSuggestionOutcome.LlmNotConfigured, "SwapSuggestions.LlmNotConfigured")]
    [InlineData(SwapSuggestionOutcome.LlmUnavailable, "SwapSuggestions.LlmUnavailable")]
    [InlineData(SwapSuggestionOutcome.InvalidModelResponse, "SwapSuggestions.InvalidModelResponse")]
    public async Task A_failed_outcome_becomes_an_unavailable_error_with_its_own_code(SwapSuggestionOutcome outcome, string code)
    {
        PlanningRun run = GivenRunAwaitingReview();
        _suggester.SuggestAsync(Arg.Any<SwapSuggestionRequest>(), Arg.Any<CancellationToken>()).Returns(new SwapSuggestionResult(outcome, []));

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(ErrorType.Unavailable);
    }

    [Fact]
    public async Task No_suggestions_left_after_cleaning_is_a_success_with_an_empty_list()
    {
        PlanningRun run = GivenRunAwaitingReview();
        _suggester.SuggestAsync(Arg.Any<SwapSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SwapSuggestionResult(SwapSuggestionOutcome.Completed, []));

        Result<SwapSuggestionsResponse> result = await HandleAsync(run, "Backend", "ok");

        result.Value.Suggestions.ShouldBeEmpty();
    }

    private static SwapChatTurnInput[] Turns(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new SwapChatTurnInput($"turn {index}", [new SwapAlternativeInput("Go", "Go", "Small.")]))];

    private SuggestSwapsHandler Handler() => new(_runs, _suggester, new SwapChatLimits(MaxTurns, MaxMessageCharacters));

    private Task<Result<SwapSuggestionsResponse>> HandleAsync(
        PlanningRun run, string layer, string message, params SwapChatTurnInput[] earlierTurns) =>
        Handler().HandleAsync(
            new SuggestSwapsCommand(_projectId.Value, run.Id.Value, layer, message, earlierTurns), TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_run_scope_goes_to_the_agent_so_it_reads_the_same_pool_as_the_run()
    {
        Domain.ResourcePool.MemberId member = Domain.ResourcePool.MemberId.New();
        PlanningScope scope = PlanningScope.ForTeams([Domain.ResourcePool.TeamId.New()], ["Platform"], [member]).Value;
        PlanningRun run = GivenRunAwaitingReview(scope);

        await HandleAsync(run, "Backend", "Something lighter");

        _sent.ShouldNotBeNull();
        _sent.Scope.ShouldNotBeNull().MemberIds.ShouldNotBeNull().Select(id => id.Value).ShouldBe([member.Value]);
        _sent.Scope.Strategy.ShouldBe(BlueprintStrategy.PreferPoolSkills);
    }

    [Fact]
    public async Task A_best_technology_run_asks_the_agent_for_the_best_technical_fit()
    {
        PlanningRun run = GivenRunAwaitingReview(PlanningScope.BestTechnology);

        await HandleAsync(run, "Backend", "Something lighter");

        _sent.ShouldNotBeNull();
        _sent.Scope.ShouldNotBeNull().Strategy.ShouldBe(BlueprintStrategy.BestTechnicalFit);
    }

    [Fact]
    public async Task An_entire_pool_run_keeps_the_agent_on_the_whole_pool_preferring_its_skills()
    {
        PlanningRun run = GivenRunAwaitingReview();

        await HandleAsync(run, "Backend", "Something lighter");

        _sent.ShouldNotBeNull();
        _sent.Scope.ShouldNotBeNull().MemberIds.ShouldBeNull();
        _sent.Scope.Strategy.ShouldBe(BlueprintStrategy.PreferPoolSkills);
    }

    private PlanningRun GivenRunAwaitingReview(PlanningScope? scope = null)
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId, scope));
        _runs.FindBlueprintAsync(run.Id, Arg.Any<CancellationToken>())
            .Returns(new StoredBlueprint(PlanningUpdates.Blueprint, null, null));
        return run;
    }

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }

    private async Task NoModelCallAsync() =>
        await _suggester.DidNotReceive().SuggestAsync(Arg.Any<SwapSuggestionRequest>(), Arg.Any<CancellationToken>());
}

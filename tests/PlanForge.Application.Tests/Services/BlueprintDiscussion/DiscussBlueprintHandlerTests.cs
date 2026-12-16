using PlanForge.Agents.Abstractions.BlueprintDiscussion;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.BlueprintDiscussion;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Models.BlueprintDiscussion;
using PlanForge.Application.Services.BlueprintDiscussion;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.BlueprintDiscussion;

public sealed class DiscussBlueprintHandlerTests
{
    private const int MaxTurns = 3;
    private const int MaxMessageCharacters = 40;

    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IBlueprintAdvisor _advisor = Substitute.For<IBlueprintAdvisor>();
    private readonly ProjectId _projectId = ProjectId.New();
    private BlueprintDiscussionRequest? _sent;

    public DiscussBlueprintHandlerTests()
    {
        _advisor.DiscussAsync(Arg.Do<BlueprintDiscussionRequest>(request => _sent = request), Arg.Any<CancellationToken>())
            .Returns(new BlueprintAdvice(
                BlueprintAdviceOutcome.Completed,
                "Because.",
                [new ProposedBlueprintChange("Frontend", "Angular", "React", "React", "Popular.", 0, OriginTag.Recommended, true)],
                ["Database"]));
    }

    [Fact]
    public async Task The_answer_comes_back_with_the_checked_changes_and_the_remaining_turns()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "Why Angular?");

        result.Value.Answer.ShouldBe("Because.");
        result.Value.ProposedChanges.ShouldBe(
            [new ProposedBlueprintChangeResponse("Frontend", "Angular", "React", "React", "Popular.", 0, OriginTag.Recommended, true)]);
        result.Value.MandatedLayersLeftOut.ShouldBe(["Database"]);
        result.Value.RemainingTurns.ShouldBe(MaxTurns - 1);
        result.Value.MaxMessageCharacters.ShouldBe(MaxMessageCharacters);
    }

    [Fact]
    public async Task The_advisor_gets_every_choice_with_its_evidence_quotes_and_the_trimmed_message()
    {
        PlanningRun run = GivenRunAwaitingReview();

        await HandleAsync(run, "  Why Angular?  ");

        _sent.ShouldNotBeNull();
        _sent.Message.ShouldBe("Why Angular?");
        _sent.EarlierTurns.ShouldBeEmpty();
        _sent.Choices.Select(choice => choice.Layer).ShouldBe(["Database", "Backend", "Frontend"]);
        DiscussedChoice database = _sent.Choices[0];
        database.Origin.ShouldBe(OriginTag.Mandated);
        database.Rationale.ShouldBe("Because.");
        database.EvidenceQuotes.ShouldBe([.. PlanningUpdates.Digest.Evidence.Select(evidence => evidence.Quote)]);
        database.PendingSwap.ShouldBeNull();
    }

    [Fact]
    public async Task A_pending_swap_is_attached_to_its_layer_whatever_the_casing()
    {
        PlanningRun run = GivenRunAwaitingReview();

        await HandleAsync(run, "ok", pending: [new PendingSwapInput(" backend ", " Go ", " Go ")]);

        _sent.ShouldNotBeNull();
        _sent.Choices.Single(choice => choice.Layer == "Backend").PendingSwap.ShouldBe(new PendingChoice("Go", "Go"));
        _sent.Choices.Where(choice => choice.Layer != "Backend").ShouldAllBe(choice => choice.PendingSwap == null);
    }

    [Fact]
    public async Task Earlier_turns_are_replayed_trimmed_and_the_remaining_turns_shrink()
    {
        PlanningRun run = GivenRunAwaitingReview();
        BlueprintTurnInput earlier = new(" first ", " answer ", [new BlueprintChangeInput(" Frontend ", " React ", " React ", " Popular. ")]);

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "Another", earlier: earlier);

        _sent.ShouldNotBeNull();
        BlueprintDiscussionTurn turn = _sent.EarlierTurns.ShouldHaveSingleItem();
        turn.Message.ShouldBe("first");
        turn.Answer.ShouldBe("answer");
        turn.ProposedChanges.ShouldHaveSingleItem().ShouldBe(new BlueprintChangeIdea("Frontend", "React", "React", "Popular."));
        result.Value.RemainingTurns.ShouldBe(MaxTurns - 2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_message_is_rejected_without_asking_the_model(string message)
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, message);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("BlueprintDiscussion.MessageEmpty");
        error.Type.ShouldBe(ErrorType.Validation);
        await NoModelCallAsync();
    }

    [Fact]
    public async Task A_message_of_exactly_the_limit_is_accepted()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, new string('a', MaxMessageCharacters));

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_message_over_the_limit_is_rejected_without_asking_the_model()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, new string('a', MaxMessageCharacters + 1));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("BlueprintDiscussion.MessageTooLong");
        error.Type.ShouldBe(ErrorType.Validation);
        await NoModelCallAsync();
    }

    [Fact]
    public async Task The_last_allowed_turn_is_accepted_and_leaves_none()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "last", earlierTurns: Turns(MaxTurns - 1));

        result.Value.RemainingTurns.ShouldBe(0);
    }

    [Fact]
    public async Task A_conversation_at_the_turn_limit_cannot_ask_again()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "one more", earlierTurns: Turns(MaxTurns));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("BlueprintDiscussion.TooManyTurns");
        error.Type.ShouldBe(ErrorType.BadRequest);
        await NoModelCallAsync();
    }

    [Theory]
    [InlineData("", "answer")]
    [InlineData("first", " ")]
    public async Task An_earlier_turn_with_an_empty_message_or_answer_is_rejected(string message, string answer)
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", earlier: new BlueprintTurnInput(message, answer, []));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.EarlierTurnInvalid");
    }

    [Fact]
    public async Task An_earlier_message_over_the_limit_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();
        BlueprintTurnInput earlier = new(new string('a', MaxMessageCharacters + 1), "answer", []);

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", earlier: earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.EarlierTurnInvalid");
        await NoModelCallAsync();
    }

    [Fact]
    public async Task An_earlier_answer_over_the_limit_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();
        BlueprintTurnInput earlier = new("first", new string('a', BlueprintAdviceLimits.MaxAnswerLength + 1), []);

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", earlier: earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.EarlierTurnInvalid");
    }

    [Fact]
    public async Task An_earlier_turn_with_too_many_changes_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();
        BlueprintChangeInput change = new("Frontend", "React", "React", "Popular.");
        BlueprintTurnInput earlier = new("first", "answer", [change, change, change, change]);

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", earlier: earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.EarlierTurnInvalid");
    }

    [Theory]
    [InlineData("", "React", "React", "Popular.")]
    [InlineData("Frontend", " ", "React", "Popular.")]
    [InlineData("Frontend", "React", "", "Popular.")]
    [InlineData("Frontend", "React", "React", "")]
    public async Task An_earlier_change_with_an_empty_field_is_rejected(string layer, string technology, string skillName, string reason)
    {
        PlanningRun run = GivenRunAwaitingReview();
        BlueprintTurnInput earlier = new("first", "answer", [new BlueprintChangeInput(layer, technology, skillName, reason)]);

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", earlier: earlier);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.EarlierTurnInvalid");
    }

    [Theory]
    [InlineData(BlueprintAdviceLimits.MaxNameLength + 1, 1, 1)]
    [InlineData(1, BlueprintAdviceLimits.MaxNameLength + 1, 1)]
    [InlineData(1, 1, BlueprintAdviceLimits.MaxNameLength + 1)]
    public async Task A_pending_swap_with_an_overlong_field_is_rejected(int layer, int technology, int skillName)
    {
        PlanningRun run = GivenRunAwaitingReview();
        PendingSwapInput swap = new(new string('a', layer), new string('a', technology), new string('a', skillName));

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", pending: [swap]);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.PendingSwapInvalid");
        await NoModelCallAsync();
    }

    [Theory]
    [InlineData("", "Go", "Go")]
    [InlineData("Backend", " ", "Go")]
    [InlineData("Backend", "Go", "")]
    public async Task A_pending_swap_with_an_empty_field_is_rejected(string layer, string technology, string skillName)
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", pending: [new PendingSwapInput(layer, technology, skillName)]);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.PendingSwapInvalid");
    }

    [Fact]
    public async Task Two_pending_swaps_for_the_same_layer_are_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(
            run, "ok", pending: [new PendingSwapInput("Backend", "Go", "Go"), new PendingSwapInput(" backend", "Rust", "Rust")]);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.PendingSwapInvalid");
    }

    [Fact]
    public async Task A_pending_swap_for_a_layer_the_blueprint_lacks_is_rejected()
    {
        PlanningRun run = GivenRunAwaitingReview();

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok", pending: [new PendingSwapInput("Cache", "Redis", "Redis")]);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("BlueprintDiscussion.PendingSwapInvalid");
        await NoModelCallAsync();
    }

    [Fact]
    public async Task A_run_that_is_not_waiting_for_the_review_is_a_conflict()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotAwaitingReview);
        await NoModelCallAsync();
    }

    [Fact]
    public async Task A_run_without_a_stored_blueprint_has_no_blueprint_yet()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok");

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.NoBlueprintYet);
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result<BlueprintDiscussionResponse> result = await Handler().HandleAsync(
            new DiscussBlueprintCommand(_projectId.Value, Guid.NewGuid(), "ok", [], []), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await NoModelCallAsync();
    }

    [Theory]
    [InlineData(BlueprintAdviceOutcome.LlmNotConfigured, "BlueprintDiscussion.LlmNotConfigured")]
    [InlineData(BlueprintAdviceOutcome.LlmUnavailable, "BlueprintDiscussion.LlmUnavailable")]
    [InlineData(BlueprintAdviceOutcome.InvalidModelResponse, "BlueprintDiscussion.InvalidModelResponse")]
    public async Task A_failed_outcome_becomes_an_unavailable_error_with_its_own_code(BlueprintAdviceOutcome outcome, string code)
    {
        PlanningRun run = GivenRunAwaitingReview();
        _advisor.DiscussAsync(Arg.Any<BlueprintDiscussionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BlueprintAdvice(outcome, string.Empty, [], []));

        Result<BlueprintDiscussionResponse> result = await HandleAsync(run, "ok");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(ErrorType.Unavailable);
    }

    private static BlueprintTurnInput[] Turns(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new BlueprintTurnInput($"turn {index}", "answer", []))];

    private DiscussBlueprintHandler Handler() => new(_runs, _advisor, new BlueprintChatLimits(MaxTurns, MaxMessageCharacters));

    private Task<Result<BlueprintDiscussionResponse>> HandleAsync(
        PlanningRun run,
        string message,
        IReadOnlyList<BlueprintTurnInput>? earlierTurns = null,
        BlueprintTurnInput? earlier = null,
        IReadOnlyList<PendingSwapInput>? pending = null) =>
        Handler().HandleAsync(
            new DiscussBlueprintCommand(
                _projectId.Value,
                run.Id.Value,
                message,
                pending ?? [],
                earlier is null ? earlierTurns ?? [] : [earlier]),
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_run_scope_goes_to_the_agent_so_it_reads_the_same_pool_as_the_run()
    {
        Domain.ResourcePool.MemberId member = Domain.ResourcePool.MemberId.New();
        PlanningScope scope = PlanningScope.ForTeams([Domain.ResourcePool.TeamId.New()], ["Platform"], [member]).Value;
        PlanningRun run = GivenRunAwaitingReview(scope);

        await HandleAsync(run, "Why Angular?");

        _sent.ShouldNotBeNull();
        _sent.Scope.ShouldNotBeNull().MemberIds.ShouldNotBeNull().Select(id => id.Value).ShouldBe([member.Value]);
        _sent.Scope.Strategy.ShouldBe(BlueprintStrategy.PreferPoolSkills);
    }

    [Fact]
    public async Task A_best_technology_run_asks_the_agent_for_the_best_technical_fit()
    {
        PlanningRun run = GivenRunAwaitingReview(PlanningScope.BestTechnology);

        await HandleAsync(run, "Why Angular?");

        _sent.ShouldNotBeNull();
        _sent.Scope.ShouldNotBeNull().Strategy.ShouldBe(BlueprintStrategy.BestTechnicalFit);
    }

    [Fact]
    public async Task An_entire_pool_run_keeps_the_agent_on_the_whole_pool_preferring_its_skills()
    {
        PlanningRun run = GivenRunAwaitingReview();

        await HandleAsync(run, "Why Angular?");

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
        await _advisor.DidNotReceive().DiscussAsync(Arg.Any<BlueprintDiscussionRequest>(), Arg.Any<CancellationToken>());
}

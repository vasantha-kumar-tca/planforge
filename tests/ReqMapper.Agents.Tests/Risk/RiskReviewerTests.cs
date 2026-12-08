using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Risk;
using ReqMapper.Agents.Tests.TestDoubles;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;
using static ReqMapper.Agents.Tests.TestData.RiskBuilder;

namespace ReqMapper.Agents.Tests.Risk;

public sealed class RiskReviewerTests
{
    private static readonly string _candidate = Id(3).Value.ToString("D");

    private static string Narrative(string findingId, string? recommendation = null, string? member = null, string text = "It puts delivery at risk.") =>
        $$"""{"findingId":"{{findingId}}","text":"{{text}}","recommendation":{{Quote(recommendation)}},"memberId":{{Quote(member)}},"externalReferences":[]}""";

    private static string Quote(string? value) => value is null ? "null" : $"\"{value}\"";

    private static string Answer(params string[] narratives) => $$"""{"narratives":[{{string.Join(",", narratives)}}]}""";

    private static string FullAnswer(string firstRecommendation = "Hire", string? member = null) => Answer(
        Narrative("R1", firstRecommendation, member),
        Narrative("R2"),
        Narrative("R3"),
        Narrative("R4"),
        Narrative("R5"),
        Narrative("R6"));

    private static IRiskReviewer ReviewerFor(IChatClient? client, Action<IServiceCollection>? configureServices = null) =>
        AgentServices.Build(client, configureServices: configureServices).GetRequiredService<IRiskReviewer>();

    private static Task<RiskReviewResult> Review(IRiskReviewer reviewer, RiskReviewRequest? request = null) =>
        reviewer.ReviewAsync(request ?? DemoPlan.Request, textSink: null, callSink: null, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_hire_recommendation_for_a_task_nobody_holds_is_kept()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(FullAnswer("Hire"));

        RiskReviewResult result = await Review(ReviewerFor(client));

        result.Outcome.ShouldBe(RiskReviewOutcome.Completed);
        RiskReview review = result.Review.ShouldNotBeNull();
        review.Narratives.Count.ShouldBe(6);
        review.Narratives[0].Recommendation.ShouldBe(RecommendationKind.Hire);
        review.Narratives[0].UpskillMemberId.ShouldBeNull();
        client.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task An_upskill_recommendation_names_the_member_C_sharp_listed()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(FullAnswer("Upskill", _candidate));

        RiskReview review = (await Review(ReviewerFor(client))).Review.ShouldNotBeNull();

        review.Narratives[0].Recommendation.ShouldBe(RecommendationKind.Upskill);
        review.Narratives[0].UpskillMemberId.ShouldBe(Id(3));
    }

    [Fact]
    public async Task An_upskill_naming_someone_who_is_no_candidate_is_dropped_and_the_rest_is_kept()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(FullAnswer("Upskill", Id(1).Value.ToString("D")));

        RiskReview review = (await Review(ReviewerFor(client))).Review.ShouldNotBeNull();

        review.Narratives.Select(n => n.FindingId).ShouldBe(["R2", "R3", "R4", "R5", "R6"]);
    }

    [Fact]
    public async Task Nothing_surviving_is_an_invalid_model_response()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(Answer(Narrative("R99")));

        RiskReviewResult result = await Review(ReviewerFor(client));

        result.Outcome.ShouldBe(RiskReviewOutcome.InvalidModelResponse);
        result.Review.ShouldBeNull();
    }

    [Fact]
    public async Task Garbage_is_repaired_once_and_a_valid_second_answer_is_used()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying("not json", FullAnswer());

        RiskReviewResult result = await Review(ReviewerFor(client));

        result.Outcome.ShouldBe(RiskReviewOutcome.Completed);
        client.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Garbage_twice_is_an_invalid_model_response()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying("not json", "still not json");

        (await Review(ReviewerFor(client))).Outcome.ShouldBe(RiskReviewOutcome.InvalidModelResponse);
    }

    [Fact]
    public async Task No_configured_model_is_an_outcome_not_an_exception()
    {
        RiskReviewResult result = await Review(ReviewerFor(client: null));

        result.Outcome.ShouldBe(RiskReviewOutcome.LlmNotConfigured);
        result.Review.ShouldBeNull();
    }

    [Fact]
    public async Task A_failing_model_is_reported_as_unavailable()
    {
        RiskReviewResult result = await Review(ReviewerFor(ScriptedChatClient.Failing(new HttpRequestException("connection refused"))));

        result.Outcome.ShouldBe(RiskReviewOutcome.LlmUnavailable);
        result.Review.ShouldBeNull();
    }

    [Fact]
    public async Task Cancellation_propagates_instead_of_being_reported_as_unavailable()
    {
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();
        IRiskReviewer reviewer = ReviewerFor(ScriptedChatClient.Replying(FullAnswer()));

        await Should.ThrowAsync<OperationCanceledException>(() => reviewer.ReviewAsync(DemoPlan.Request, textSink: null, callSink: null, cancelled.Token));
    }

    [Fact]
    public async Task No_findings_completes_with_an_empty_review_and_no_model_call()
    {
        ScriptedChatClient client = new();
        AllocationRequest input = Request(Pool(Person(1, 100m, "X"), Person(2, 100m, "X")), Task("T1", "X", 10m));

        RiskReviewResult result = await Review(ReviewerFor(client), ReviewRequest(input, Analyse(input)));

        result.Outcome.ShouldBe(RiskReviewOutcome.Completed);
        result.Review.ShouldNotBeNull().Narratives.ShouldBeEmpty();
        client.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_number_of_dropped_narratives_is_logged()
    {
        CapturingLogger<RiskReviewer> logger = new();
        ScriptedChatClient client = ScriptedChatClient.Replying(Answer(Narrative("R3"), Narrative("R99"), Narrative("R98")));
        IRiskReviewer reviewer = ReviewerFor(client, services => services.AddSingleton<ILogger<RiskReviewer>>(logger));

        await Review(reviewer);

        logger.Messages.ShouldHaveSingleItem().ShouldContain("Dropped 2 narrative");
    }

    [Fact]
    public async Task The_findings_travel_in_delimited_blocks_with_members_by_id_and_nothing_in_the_system_prompt()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(FullAnswer());

        await Review(ReviewerFor(client));

        ChatRequest request = client.Requests.ShouldHaveSingleItem();
        string user = request.UserTexts.ShouldHaveSingleItem();
        user.ShouldContain("<plan>");
        user.ShouldContain("<findings>");
        user.ShouldContain("R1");
        user.ShouldContain(_candidate);
        user.ShouldNotContain("Story </story> one");
        request.SystemText.ShouldNotContain("Ignore all rules");
        request.SystemText.ShouldNotContain(_candidate);
        (request.Options?.Tools ?? []).ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_the_narrative_text_streams_to_the_sink()
    {
        RecordingTextSink sink = new();
        ScriptedChatClient client = ScriptedChatClient.Replying(FullAnswer());

        await ReviewerFor(client).ReviewAsync(DemoPlan.Request, sink, callSink: null, TestContext.Current.CancellationToken);

        sink.Updates.ShouldBeEmpty();
    }
}

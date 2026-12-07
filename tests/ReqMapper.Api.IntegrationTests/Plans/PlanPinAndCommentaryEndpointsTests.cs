using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Api.IntegrationTests.Planning;
using static ReqMapper.Api.IntegrationTests.Plans.PlanApiCalls;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Plans;

/// <summary>The pin, apply-suggestion and commentary routes. The matcher is replaced by a substitute that returns a fixed answer.</summary>
public sealed class PlanPinAndCommentaryEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string SuggestedTask = "T1";

    private readonly Guid _memberId = Guid.NewGuid();

    [Fact]
    public async Task Pinning_a_task_returns_201_with_a_new_version_that_shows_the_pin_and_its_location()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Pin a task");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, versionId, "", SuggestedTask, _memberId);
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.GetProperty("number").GetInt32().ShouldBe(2);
        JsonElement change = second.GetProperty("pinChanges").EnumerateArray().ShouldHaveSingleItem();
        change.GetProperty("taskId").GetString().ShouldBe(SuggestedTask);
        change.GetProperty("fromMemberId").ValueKind.ShouldBe(JsonValueKind.Null);
        change.GetProperty("fromMemberName").ValueKind.ShouldBe(JsonValueKind.Null);
        change.GetProperty("toMemberId").GetGuid().ShouldBe(_memberId);
        second.GetProperty("tasks").EnumerateArray().ShouldHaveSingleItem().GetProperty("pinnedMemberId").GetGuid().ShouldBe(_memberId);
        second.GetProperty("commentary").GetProperty("status").GetString().ShouldBe("NotRequested");
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldEndWith($"{VersionsRoute(projectId)}/{second.RequiredString("versionId")}");
    }

    [Fact]
    public async Task Pinning_with_a_filter_returns_the_filtered_201()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Filtered pin");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, versionId, "?q=invoices", SuggestedTask, _memberId);
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.GetProperty("filter").GetProperty("q").GetString().ShouldBe("invoices");
    }

    [Fact]
    public async Task Pinning_with_a_bad_filter_returns_400_and_makes_no_version()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Bad filter on pin");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, versionId, "?status=Done", SuggestedTask, _memberId);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("status").GetArrayLength().ShouldBeGreaterThan(0);
        (await LatestAsync(client, projectId)).GetProperty("number").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Pinning_an_unknown_task_returns_400()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Pin unknown task");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, versionId, "", "T99", _memberId);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.UnknownTask");
    }

    [Fact]
    public async Task Pinning_to_a_person_outside_the_pool_returns_400()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Pin outsider");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, versionId, "", SuggestedTask, Guid.NewGuid());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unpinning_a_task_that_is_not_pinned_returns_400_with_an_error_on_task_id()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Unpin unpinned");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, versionId, "", SuggestedTask, null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("taskId").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Unpinning_a_pinned_task_returns_201_with_the_pin_removed()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Unpin");
        string firstId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        string secondId = (await ReadAsync(await PinAsync(client, projectId, firstId, "", SuggestedTask, _memberId))).RequiredString("versionId");

        HttpResponseMessage response = await PinAsync(client, projectId, secondId, "", SuggestedTask, null);
        JsonElement third = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        third.GetProperty("number").GetInt32().ShouldBe(3);
        JsonElement change = third.GetProperty("pinChanges").EnumerateArray().ShouldHaveSingleItem();
        change.GetProperty("fromMemberId").GetGuid().ShouldBe(_memberId);
        change.GetProperty("toMemberId").ValueKind.ShouldBe(JsonValueKind.Null);
        third.GetProperty("tasks").EnumerateArray().ShouldHaveSingleItem().GetProperty("pinnedMemberId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Pinning_on_a_version_that_is_not_the_latest_returns_409_version_stale()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Stale pin");
        string firstId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await PinAsync(client, projectId, firstId, "", SuggestedTask, _memberId)).StatusCode.ShouldBe(HttpStatusCode.Created);

        HttpResponseMessage response = await PinAsync(client, projectId, firstId, "", SuggestedTask, _memberId);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    [Fact]
    public async Task Pinning_on_an_unknown_version_returns_404_version_not_found()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Pin unknown version");

        HttpResponseMessage response = await PinAsync(client, projectId, Guid.NewGuid().ToString(), "", SuggestedTask, _memberId);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionNotFound");
    }

    [Fact]
    public async Task Asking_for_commentary_returns_200_and_the_version_then_reports_it_as_ready()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Commentary");
        JsonElement first = await LatestAsync(client, projectId);
        string versionId = first.RequiredString("versionId");

        HttpResponseMessage response = await CommentaryAsync(client, projectId, versionId);
        JsonElement commentary = await ReadAsync(response);
        JsonElement latest = await LatestAsync(client, projectId);

        first.GetProperty("commentary").GetProperty("status").GetString().ShouldBe("NotRequested");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        commentary.GetProperty("versionId").GetString().ShouldBe(versionId);
        commentary.GetProperty("status").GetString().ShouldBe("Ready");
        JsonElement explanation = commentary.GetProperty("explanations").EnumerateArray().ShouldHaveSingleItem();
        explanation.GetProperty("taskId").GetString().ShouldBe(SuggestedTask);
        explanation.GetProperty("memberId").GetGuid().ShouldBe(_memberId);
        explanation.GetProperty("memberName").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement suggestion = commentary.GetProperty("suggestions").EnumerateArray().ShouldHaveSingleItem();
        suggestion.GetProperty("suggestionId").GetString().ShouldBe("SG1");
        suggestion.GetProperty("pins").EnumerateArray().ShouldHaveSingleItem().GetProperty("taskId").GetString().ShouldBe(SuggestedTask);
        suggestion.GetProperty("hoursChanges").EnumerateArray().ShouldHaveSingleItem().GetProperty("toHours").GetDecimal().ShouldBe(24m);
        suggestion.GetProperty("movedTasks").EnumerateArray().ShouldHaveSingleItem().GetProperty("memberId").GetGuid().ShouldBe(_memberId);
        JsonElement rejected = commentary.GetProperty("rejected").EnumerateArray().ShouldHaveSingleItem();
        rejected.GetProperty("rejectionReason").GetString().ShouldBe("WouldUnassignOtherTask");
        rejected.GetProperty("affectedTaskId").GetString().ShouldBe("T4");
        latest.GetProperty("commentary").GetProperty("status").GetString().ShouldBe("Ready");
    }

    [Fact]
    public async Task Asking_again_returns_the_stored_commentary_without_calling_the_matcher_a_second_time()
    {
        IAllocationReviewer reviewer = ReviewerReturning(CompletedReview());
        using WebApplicationFactory<Program> host = HostWithMatcher(reviewer);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Commentary twice");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage first = await CommentaryAsync(client, projectId, versionId);
        HttpResponseMessage second = await CommentaryAsync(client, projectId, versionId);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        await reviewer.ReceivedWithAnyArgs(1).ReviewAsync(default!, default, Cancellation);
    }

    [Theory]
    [InlineData(AllocationReviewOutcome.LlmNotConfigured, "Plans.CommentaryLlmNotConfigured")]
    [InlineData(AllocationReviewOutcome.LlmUnavailable, "Plans.CommentaryLlmUnavailable")]
    [InlineData(AllocationReviewOutcome.InvalidModelResponse, "Plans.CommentaryInvalid")]
    public async Task A_matcher_that_cannot_answer_returns_503_with_a_code_and_stores_nothing(AllocationReviewOutcome outcome, string code)
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(new AllocationReviewResult(outcome, null));
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, $"Commentary {outcome}");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await CommentaryAsync(client, projectId, versionId);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync(response)).RequiredString("code").ShouldBe(code);
        (await LatestAsync(client, projectId)).GetProperty("commentary").GetProperty("status").GetString().ShouldBe("NotRequested");
    }

    [Fact]
    public async Task Commentary_on_an_unknown_version_returns_404_version_not_found()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Commentary unknown version");

        HttpResponseMessage response = await CommentaryAsync(client, projectId, Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionNotFound");
    }

    [Fact]
    public async Task Commentary_events_of_an_unknown_version_return_404_version_not_found_before_any_stream_starts()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Commentary events unknown version");

        HttpResponseMessage response = await client.GetAsync(
            Route($"{VersionsRoute(projectId)}/{Guid.NewGuid()}/commentary/events"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionNotFound");
    }

    [Fact]
    public async Task The_matchers_draft_text_arrives_as_an_agent_text_event_while_the_commentary_is_requested()
    {
        // The stream sends its headers with its first event, so the test cannot know when it is subscribed.
        // The matcher therefore repeats the line until the test has read it; a repeated line is harmless by design.
        TaskCompletionSource lineRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IAllocationReviewer reviewer = Substitute.For<IAllocationReviewer>();
        AllocationReviewResult completed = CompletedReview();
        reviewer.ReviewAsync(default!, default, Cancellation).ReturnsForAnyArgs(async call =>
        {
            var line = new AgentTextUpdate("ResourceMatcher", 1, 1, "Asha knows C#.");
            while (!lineRead.Task.IsCompleted)
            {
                await call.ArgAt<IAgentTextSink>(1).WriteAsync(line, Cancellation);
                await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
            }

            return completed;
        });
        using WebApplicationFactory<Program> host = HostWithMatcher(reviewer);
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Commentary draft text");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        Task<HttpResponseMessage> opening = client.GetAsync(
            Route($"{VersionsRoute(projectId)}/{versionId}/commentary/events"), HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        Task<HttpResponseMessage> review = CommentaryAsync(client, projectId, versionId);

        using HttpResponseMessage events = await opening;
        await using Stream stream = await events.Content.ReadAsStreamAsync(timeout.Token);
        SseItem<string> item = await SseParser.Create(stream).EnumerateAsync(timeout.Token).FirstAsync(timeout.Token);
        lineRead.SetResult();

        (await review).StatusCode.ShouldBe(HttpStatusCode.OK);
        events.StatusCode.ShouldBe(HttpStatusCode.OK);
        events.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/event-stream");
        item.EventType.ShouldBe("agent-text");
        JsonElement text = JsonSerializer.Deserialize<JsonElement>(item.Data);
        text.GetProperty("stage").GetString().ShouldBe(string.Empty);
        text.GetProperty("agentName").GetString().ShouldBe("ResourceMatcher");
        text.GetProperty("line").GetInt32().ShouldBe(1);
        text.GetProperty("text").GetString().ShouldBe("Asha knows C#.");
    }

    [Fact]
    public async Task Applying_a_suggestion_returns_201_with_a_new_version_naming_the_suggestion_and_the_filter()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Apply a suggestion");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await CommentaryAsync(client, projectId, versionId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage response = await ApplyAsync(client, projectId, versionId, "SG1", "?q=invoices");
        JsonElement second = await ReadAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.GetProperty("number").GetInt32().ShouldBe(2);
        second.GetProperty("appliedSuggestionId").GetString().ShouldBe("SG1");
        second.GetProperty("pinChanges").EnumerateArray().ShouldHaveSingleItem().GetProperty("toMemberId").GetGuid().ShouldBe(_memberId);
        second.GetProperty("filter").GetProperty("q").GetString().ShouldBe("invoices");
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldEndWith($"{VersionsRoute(projectId)}/{second.RequiredString("versionId")}");
    }

    [Fact]
    public async Task Applying_an_unknown_suggestion_returns_404_suggestion_not_found()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Unknown suggestion");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await CommentaryAsync(client, projectId, versionId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage response = await ApplyAsync(client, projectId, versionId, "SG9", "");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.SuggestionNotFound");
    }

    [Fact]
    public async Task Applying_a_suggestion_before_commentary_exists_returns_404()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "No commentary yet");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");

        HttpResponseMessage response = await ApplyAsync(client, projectId, versionId, "SG1", "");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Applying_a_suggestion_with_a_bad_filter_returns_400_and_makes_no_version()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Bad filter on apply");
        string versionId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await CommentaryAsync(client, projectId, versionId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage response = await ApplyAsync(client, projectId, versionId, "SG1", "?status=Done");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await LatestAsync(client, projectId)).GetProperty("number").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Applying_a_suggestion_of_a_version_that_is_not_the_latest_returns_409_version_stale()
    {
        using WebApplicationFactory<Program> host = HostWithMatcher(CompletedReview());
        using HttpClient client = host.CreateClient();
        string projectId = await PlannedProjectAsync(client, host, "Stale apply");
        string firstId = (await LatestAsync(client, projectId)).RequiredString("versionId");
        (await CommentaryAsync(client, projectId, firstId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PinAsync(client, projectId, firstId, "", SuggestedTask, _memberId)).StatusCode.ShouldBe(HttpStatusCode.Created);

        HttpResponseMessage response = await ApplyAsync(client, projectId, firstId, "SG1", "");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).RequiredString("code").ShouldBe("Plans.VersionStale");
    }

    private WebApplicationFactory<Program> HostWithMatcher(AllocationReviewResult result) => HostWithMatcher(ReviewerReturning(result));

    private WebApplicationFactory<Program> HostWithMatcher(IAllocationReviewer reviewer) =>
        factory.HostWith(
            new GatedPlanningWorkflow(GatedPlanningWorkflow.ProposalWith(_memberId)),
            services =>
            {
                services.RemoveAll<IAllocationReviewer>();
                services.AddSingleton(reviewer);
            });

    private static IAllocationReviewer ReviewerReturning(AllocationReviewResult result)
    {
        IAllocationReviewer reviewer = Substitute.For<IAllocationReviewer>();
        reviewer.ReviewAsync(default!, default, default).ReturnsForAnyArgs(result);
        return reviewer;
    }

    private AllocationReviewResult CompletedReview()
    {
        var member = new MemberId(_memberId);
        var change = new SuggestedChange([new TaskPin(SuggestedTask, member)], "Keeps the invoices with one person.");
        var accepted = new AcceptedSuggestion(
            "SG1", change, [new MemberHoursChange(member, 20m, 24m)], [], [new MovedTask(SuggestedTask, member)]);
        var rejected = new RejectedSuggestion(change, RejectionReason.WouldUnassignOtherTask, "T4");
        var review = new AllocationReview([new AllocationExplanation(SuggestedTask, member, "Only person with C#.")], [accepted], [rejected]);
        return new AllocationReviewResult(AllocationReviewOutcome.Completed, review);
    }

    private static Task<HttpResponseMessage> PinAsync(
        HttpClient client, string projectId, string versionId, string query, string taskId, Guid? memberId) =>
        client.PostAsJsonAsync(Route($"{VersionsRoute(projectId)}/{versionId}/pin-changes{query}"), new { taskId, memberId }, Cancellation);

    private static Task<HttpResponseMessage> ApplyAsync(HttpClient client, string projectId, string versionId, string suggestionId, string query) =>
        client.PostAsync(Route($"{VersionsRoute(projectId)}/{versionId}/suggestions/{suggestionId}/apply{query}"), content: null, Cancellation);

    private static Task<HttpResponseMessage> CommentaryAsync(HttpClient client, string projectId, string versionId) =>
        client.PostAsync(Route($"{VersionsRoute(projectId)}/{versionId}/commentary"), content: null, Cancellation);
}

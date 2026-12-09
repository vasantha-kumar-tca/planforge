using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.BlueprintDiscussion;
using ReqMapper.Agents.Abstractions.Planning;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Planning;

/// <summary>
/// The blueprint-discussion route with a fake <see cref="IBlueprintAdvisor"/>, so no model is called, on a run that waits
/// for the blueprint review (a gated planning workflow). The limits are the checked-in ones: 8 turns, 500 characters.
/// </summary>
public sealed class BlueprintDiscussionEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Markdown = "# Data\n\nUse PostgreSQL.\n";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private readonly IBlueprintAdvisor _advisor = Substitute.For<IBlueprintAdvisor>();

    [Fact]
    public async Task A_question_returns_the_answer_the_checked_changes_and_the_remaining_turns()
    {
        GivenAdvice(
            BlueprintAdviceOutcome.Completed,
            "Because.",
            [new ProposedBlueprintChange("Backend", "ASP.NET Core", "Go", "Go", "Small.", 2, OriginTag.PoolAligned, false)],
            ["Database"]);
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { message = "Why?" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement body = await ReadAsync(response);
        body.RequiredString("answer").ShouldBe("Because.");
        body.GetProperty("remainingTurns").GetInt32().ShouldBe(7);
        body.GetProperty("maxMessageCharacters").GetInt32().ShouldBe(500);
        body.GetProperty("mandatedLayersLeftOut").EnumerateArray().Select(item => item.GetString()).ShouldBe(["Database"]);
        JsonElement change = body.GetProperty("proposedChanges").EnumerateArray().ShouldHaveSingleItem();
        change.RequiredString("layer").ShouldBe("Backend");
        change.RequiredString("currentTechnology").ShouldBe("ASP.NET Core");
        change.RequiredString("technology").ShouldBe("Go");
        change.GetProperty("poolHolderCount").GetInt32().ShouldBe(2);
        change.RequiredString("originIfAccepted").ShouldBe("PoolAligned");
        change.GetProperty("potentialGap").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Pending_swaps_and_earlier_turns_reach_the_advisor()
    {
        GivenAdvice(BlueprintAdviceOutcome.Completed, "ok", [], []);
        (HttpClient client, string route) = await ClientAndRouteAsync();
        object[] turns = [new { message = "first", answer = "a", proposedChanges = new[] { new { layer = "Backend", technology = "Go", skillName = "Go", reason = "Small." } } }];

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(route),
            new { message = "again", pendingSwaps = new[] { new { layer = "Backend", technology = "Go", skillName = "Go" } }, earlierTurns = turns },
            Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await _advisor.Received(1).DiscussAsync(
            Arg.Is<BlueprintDiscussionRequest>(request =>
                request.Message == "again"
                && request.EarlierTurns.Count == 1
                && request.Choices.Any(choice => choice.Layer == "Backend" && choice.PendingSwap == new PendingChoice("Go", "Go"))),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_body_without_a_message_returns_400_on_the_message_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "message");
        await _advisor.DidNotReceive().DiscussAsync(Arg.Any<BlueprintDiscussionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_message_over_the_limit_returns_400_on_the_message_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { message = new string('a', 501) }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "message");
    }

    [Fact]
    public async Task A_message_over_a_configured_lower_limit_returns_400_while_one_at_it_is_answered()
    {
        GivenAdvice(BlueprintAdviceOutcome.Completed, "ok", [], []);
        (HttpClient client, string route) = await ClientAndRouteAsync(maxMessageCharacters: 300);

        HttpResponseMessage tooLong = await client.PostAsJsonAsync(Route(route), new { message = new string('a', 301) }, Cancellation);
        HttpResponseMessage atLimit = await client.PostAsJsonAsync(Route(route), new { message = new string('a', 300) }, Cancellation);

        await ShouldBeValidationProblemAsync(tooLong, "message");
        atLimit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(atLimit)).GetProperty("maxMessageCharacters").GetInt32().ShouldBe(300);
    }

    [Fact]
    public async Task A_conversation_at_the_turn_limit_returns_400_with_its_code()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();
        object[] turns = [.. Enumerable.Range(0, 8).Select(_ => new { message = "x", answer = "a", proposedChanges = Array.Empty<object>() })];

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { message = "again", earlierTurns = turns }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("BlueprintDiscussion.TooManyTurns");
    }

    [Fact]
    public async Task An_earlier_turn_without_an_answer_returns_400_on_the_earlier_turns_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();
        object[] turns = [new { message = "x", proposedChanges = Array.Empty<object>() }];

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { message = "again", earlierTurns = turns }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "earlierTurns");
    }

    [Fact]
    public async Task An_earlier_change_with_an_empty_field_returns_400_on_the_earlier_turns_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();
        object[] turns = [new { message = "x", answer = "a", proposedChanges = new[] { new { layer = "Backend", technology = "", skillName = "Go", reason = "Small." } } }];

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { message = "again", earlierTurns = turns }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "earlierTurns");
    }

    [Fact]
    public async Task A_pending_swap_for_an_unknown_layer_returns_400_on_the_pending_swaps_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(route), new { message = "ok", pendingSwaps = new[] { new { layer = "Cache", technology = "Redis", skillName = "Redis" } } }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "pendingSwaps");
    }

    [Fact]
    public async Task An_unknown_run_returns_404()
    {
        HttpClient client = HostWith(new GatedPlanningWorkflow()).CreateClient();
        string projectId = await CreateProjectAsync(client, "Discuss unknown run");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{ProjectsRoute}/{projectId}/planning-runs/{Guid.NewGuid()}/blueprint/discussion"), new { message = "ok" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_run_that_is_not_waiting_for_the_review_returns_409()
    {
        HttpClient client = HostWith(new GatedPlanningWorkflow()).CreateClient();
        string projectId = await CreateProjectAsync(client, "Discuss too early");
        await UploadReadyDocumentAsync(client, projectId);
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{ProjectsRoute}/{projectId}/planning-runs/{runId}/blueprint/discussion"), new { message = "ok" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.RunNotAwaitingReview");
    }

    [Theory]
    [InlineData(BlueprintAdviceOutcome.LlmNotConfigured, "BlueprintDiscussion.LlmNotConfigured")]
    [InlineData(BlueprintAdviceOutcome.LlmUnavailable, "BlueprintDiscussion.LlmUnavailable")]
    [InlineData(BlueprintAdviceOutcome.InvalidModelResponse, "BlueprintDiscussion.InvalidModelResponse")]
    public async Task A_model_failure_returns_503_with_its_own_code(BlueprintAdviceOutcome outcome, string code)
    {
        GivenAdvice(outcome, string.Empty, [], []);
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { message = "ok" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe(code);
    }

    private static async Task ShouldBeValidationProblemAsync(HttpResponseMessage response, string field)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty(field).GetArrayLength().ShouldBeGreaterThan(0);
    }

    private void GivenAdvice(
        BlueprintAdviceOutcome outcome, string answer, IReadOnlyList<ProposedBlueprintChange> changes, IReadOnlyList<string> leftOut) =>
        _advisor.DiscussAsync(Arg.Any<BlueprintDiscussionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BlueprintAdvice(outcome, answer, changes, leftOut));

    private async Task<(HttpClient Client, string Route)> ClientAndRouteAsync(int? maxMessageCharacters = null)
    {
        GatedPlanningWorkflow workflow = new();
        HttpClient client = HostWith(workflow, maxMessageCharacters).CreateClient();
        string projectId = await CreateProjectAsync(client, $"Blueprint discussion {Guid.NewGuid():N}");
        await UploadReadyDocumentAsync(client, projectId);
        string runId = await StartRunAsync(client, projectId);
        workflow.Release();
        await WaitUntilAwaitingReviewAsync(client, projectId, runId);

        return (client, $"{ProjectsRoute}/{projectId}/planning-runs/{runId}/blueprint/discussion");
    }

    private WebApplicationFactory<Program> HostWith(GatedPlanningWorkflow workflow, int? maxMessageCharacters = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            if (maxMessageCharacters is { } limit)
            {
                builder.UseSetting("BlueprintChat:MaxMessageCharacters", limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPlanningWorkflow>();
                services.AddSingleton<IPlanningWorkflow>(workflow);
                services.RemoveAll<IBlueprintAdvisor>();
                services.AddScoped(_ => _advisor);
            });
        });

    private static async Task UploadReadyDocumentAsync(HttpClient client, string projectId)
    {
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", Markdown);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
    }

    private static async Task<string> StartRunAsync(HttpClient client, string projectId)
    {
        HttpResponseMessage response = await client.PostAsync(Route($"{ProjectsRoute}/{projectId}/planning-runs"), content: null, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return (await ReadAsync(response)).RequiredString("runId");
    }

    private static async Task WaitUntilAwaitingReviewAsync(HttpClient client, string projectId, string runId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_timeout);
        while (true)
        {
            HttpResponseMessage response = await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/planning-runs/{runId}"), timeout.Token);
            if ((await ReadAsync(response)).GetProperty("status").GetString() == "AwaitingBlueprintReview")
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}

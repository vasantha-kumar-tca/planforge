using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.SwapSuggestions;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;
using SwapSuggestionResult = ReqMapper.Agents.Abstractions.SwapSuggestions.SwapSuggestions;

namespace ReqMapper.Api.IntegrationTests.Planning;

/// <summary>
/// The swap-suggestion route with a fake <see cref="ISwapSuggester"/>, so no model is called, on a run that waits for the
/// blueprint review (a gated planning workflow). The limits are the checked-in ones: 6 turns, 500 characters.
/// </summary>
public sealed class SwapSuggestionEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Markdown = "# Data\n\nUse PostgreSQL.\n";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private readonly ISwapSuggester _suggester = Substitute.For<ISwapSuggester>();

    [Fact]
    public async Task Asking_for_a_layer_returns_the_alternatives_with_pool_counts_and_the_remaining_turns()
    {
        GivenAnswer(SwapSuggestionOutcome.Completed, new SuggestedSwap("Go", "Go", "Small services.", 2), new SuggestedSwap("Rust", "Rust", "Fast.", 0));
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(route), new { layer = "Backend", message = "something lighter", earlierTurns = Array.Empty<object>() }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement body = await ReadAsync(response);
        body.GetProperty("remainingTurns").GetInt32().ShouldBe(5);
        body.GetProperty("maxMessageCharacters").GetInt32().ShouldBe(500);
        JsonElement[] suggestions = [.. body.GetProperty("suggestions").EnumerateArray()];
        suggestions.Select(item => item.RequiredString("technology")).ShouldBe(["Go", "Rust"]);
        suggestions[0].RequiredString("skillName").ShouldBe("Go");
        suggestions[0].RequiredString("reason").ShouldBe("Small services.");
        suggestions.Select(item => item.GetProperty("poolHolderCount").GetInt32()).ShouldBe([2, 0]);
    }

    [Fact]
    public async Task A_body_without_a_message_or_earlier_turns_is_an_empty_first_turn()
    {
        GivenAnswer(SwapSuggestionOutcome.Completed);
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { layer = "Backend" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(response)).GetProperty("suggestions").GetArrayLength().ShouldBe(0);
        await _suggester.Received(1).SuggestAsync(
            Arg.Is<SwapSuggestionRequest>(request => request.Message.Length == 0 && request.EarlierTurns.Count == 0 && request.Layer == "Backend"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_message_over_the_limit_returns_400_on_the_message_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(route), new { layer = "Backend", message = new string('a', 501) }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "message");
        await _suggester.DidNotReceive().SuggestAsync(Arg.Any<SwapSuggestionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_conversation_at_the_turn_limit_returns_400_with_its_code()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();
        object[] turns = [.. Enumerable.Range(0, 6).Select(_ => new { message = "x", suggestions = new[] { new { technology = "Go", skillName = "Go", reason = "Small." } } })];

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(route), new { layer = "Backend", message = "again", earlierTurns = turns }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("SwapSuggestions.TooManyTurns");
    }

    [Fact]
    public async Task An_earlier_suggestion_with_an_empty_field_returns_400_on_the_earlier_turns_field()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();
        object[] turns = [new { message = "x", suggestions = new[] { new { technology = "", skillName = "Go", reason = "Small." } } }];

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(route), new { layer = "Backend", message = "again", earlierTurns = turns }, Cancellation);

        await ShouldBeValidationProblemAsync(response, "earlierTurns");
    }

    [Fact]
    public async Task An_unknown_layer_returns_400()
    {
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { layer = "Cache", message = "" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.UnknownBlueprintLayer");
    }

    [Fact]
    public async Task An_unknown_run_returns_404()
    {
        WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Swap unknown run");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{ProjectsRoute}/{projectId}/planning-runs/{Guid.NewGuid()}/blueprint/swap-suggestions"), new { layer = "Backend" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_run_that_is_not_waiting_for_the_review_returns_409()
    {
        WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Swap too early");
        await UploadReadyDocumentAsync(client, projectId);
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route($"{ProjectsRoute}/{projectId}/planning-runs/{runId}/blueprint/swap-suggestions"), new { layer = "Backend" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.RunNotAwaitingReview");
    }

    [Theory]
    [InlineData(SwapSuggestionOutcome.LlmNotConfigured, "SwapSuggestions.LlmNotConfigured")]
    [InlineData(SwapSuggestionOutcome.LlmUnavailable, "SwapSuggestions.LlmUnavailable")]
    [InlineData(SwapSuggestionOutcome.InvalidModelResponse, "SwapSuggestions.InvalidModelResponse")]
    public async Task A_model_failure_returns_503_with_its_own_code(SwapSuggestionOutcome outcome, string code)
    {
        GivenAnswer(outcome);
        (HttpClient client, string route) = await ClientAndRouteAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(route), new { layer = "Backend", message = "" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe(code);
    }

    private static async Task ShouldBeValidationProblemAsync(HttpResponseMessage response, string field)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty(field).GetArrayLength().ShouldBeGreaterThan(0);
    }

    private void GivenAnswer(SwapSuggestionOutcome outcome, params SuggestedSwap[] suggestions) =>
        _suggester.SuggestAsync(Arg.Any<SwapSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SwapSuggestionResult(outcome, suggestions));

    private async Task<(HttpClient Client, string Route)> ClientAndRouteAsync()
    {
        GatedPlanningWorkflow workflow = new();
        HttpClient client = HostWith(workflow).CreateClient();
        string projectId = await CreateProjectAsync(client, $"Swap suggestions {Guid.NewGuid():N}");
        await UploadReadyDocumentAsync(client, projectId);
        string runId = await StartRunAsync(client, projectId);
        workflow.Release();
        await WaitUntilAwaitingReviewAsync(client, projectId, runId);

        return (client, $"{ProjectsRoute}/{projectId}/planning-runs/{runId}/blueprint/swap-suggestions");
    }

    private WebApplicationFactory<Program> HostWith(GatedPlanningWorkflow workflow) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlanningWorkflow>();
            services.AddSingleton<IPlanningWorkflow>(workflow);
            services.RemoveAll<ISwapSuggester>();
            services.AddScoped(_ => _suggester);
        }));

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

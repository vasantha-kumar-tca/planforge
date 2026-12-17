using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PlanForge.Agents.Abstractions.Planning;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;
using LibraryRunId = PlanForge.Agents.Abstractions.Planning.PlanningRunId;

namespace PlanForge.Api.IntegrationTests.Planning;

public sealed class PlanningRunEndpointsTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string Markdown = "# Data\n\nUse PostgreSQL.\n\n## Billing\n\nInvoices are sent monthly.\n";
    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);
    private static readonly DateTimeOffset _savedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static string RunsRoute(string projectId) => $"{ProjectsRoute}/{projectId}/planning-runs";

    private static string RunRoute(string projectId, string runId) => $"{RunsRoute(projectId)}/{runId}";

    [Fact]
    public async Task Starting_a_run_returns_202_with_the_run_id_and_a_location_that_reads_the_run()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Start a run");

        HttpResponseMessage response = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string runId = (await ReadAsync(response)).RequiredString("runId");
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldEndWith(RunRoute(projectId, runId));
        JsonElement run = await GetRunAsync(client, projectId, runId);
        run.GetProperty("status").GetString().ShouldBe("Running");
        run.GetProperty("projectId").GetString().ShouldBe(projectId);
        run.GetProperty("failure").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Starting_a_run_for_an_unknown_project_returns_404()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();

        HttpResponseMessage response = await client.PostAsync(Route(RunsRoute(Guid.NewGuid().ToString())), content: null, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Projects.ProjectNotFound");
    }

    [Fact]
    public async Task Starting_a_run_without_a_ready_document_returns_422()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "No documents");

        HttpResponseMessage response = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.NoReadyDocuments");
    }

    [Fact]
    public async Task Starting_a_second_run_while_one_is_running_returns_409()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Two runs");
        await StartRunAsync(client, projectId);

        HttpResponseMessage second = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(second)).GetProperty("code").GetString().ShouldBe("Planning.RunAlreadyActive");
    }

    [Fact]
    public async Task Reading_an_unknown_run_returns_404()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Unknown run");
        string unknownRun = Guid.NewGuid().ToString();

        HttpResponseMessage run = await client.GetAsync(Route(RunRoute(projectId, unknownRun)), Cancellation);
        HttpResponseMessage evidence = await client.GetAsync(Route($"{RunRoute(projectId, unknownRun)}/evidence"), Cancellation);

        run.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        evidence.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(run)).GetProperty("code").GetString().ShouldBe("Planning.RunNotFound");
    }

    [Fact]
    public async Task The_evidence_of_a_run_that_has_not_analysed_anything_yet_returns_409()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Early evidence");
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage response = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/evidence"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.NoEvidenceYet");
    }

    [Fact]
    public async Task A_run_waiting_for_the_review_shows_its_progress_and_serves_its_evidence()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Complete a run");
        string runId = await StartRunAsync(client, projectId);

        workflow.Release();
        JsonElement run = await WaitUntilFinishedAsync(client, projectId, runId);
        HttpResponseMessage response = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/evidence"), Cancellation);

        run.GetProperty("status").GetString().ShouldBe("AwaitingBlueprintReview");
        run.GetProperty("warnings").GetArrayLength().ShouldBe(0);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement digest = await ReadAsync(response);
        digest.GetProperty("chunksAnalysed").GetInt32().ShouldBe(GatedPlanningWorkflow.Digest.ChunksAnalysed);
        digest.GetProperty("capabilities").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("evidenceIds").EnumerateArray().Select(id => id.GetInt32()).ShouldBe([1]);
        digest.GetProperty("technologies").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("stance").GetString().ShouldBe("Mandated");
        JsonElement quote = digest.GetProperty("evidence").EnumerateArray().ShouldHaveSingleItem();
        quote.GetProperty("quote").GetString().ShouldBe("Use PostgreSQL.");
        quote.GetProperty("documentName").GetString().ShouldBe("spec.md");
    }

    [Fact]
    public async Task The_latest_run_of_a_project_without_runs_returns_404_and_otherwise_the_newest_run()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Latest run");

        HttpResponseMessage none = await client.GetAsync(Route($"{RunsRoute(projectId)}/latest"), Cancellation);
        string runId = await StartRunAsync(client, projectId);
        HttpResponseMessage latest = await client.GetAsync(Route($"{RunsRoute(projectId)}/latest"), Cancellation);

        none.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(none)).GetProperty("code").GetString().ShouldBe("Planning.NoRunYet");
        latest.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(latest)).RequiredString("runId").ShouldBe(runId);
    }

    [Fact]
    public async Task The_first_event_of_the_stream_is_the_current_state_and_the_stream_ends_when_the_run_waits_for_the_review()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Stream a run");
        string runId = await StartRunAsync(client, projectId);

        Task<IReadOnlyList<JsonElement>> reading = ReadRunEventsUntilClosedAsync(client, projectId, runId);
        workflow.Release();
        IReadOnlyList<JsonElement> events = await reading;

        events[0].GetProperty("runId").GetString().ShouldBe(runId);
        events[0].GetProperty("status").GetString().ShouldBe("Running");
        events[^1].GetProperty("status").GetString().ShouldBe("AwaitingBlueprintReview");
        events.Count(progress => progress.GetProperty("status").GetString() != "Running").ShouldBe(1);
    }

    [Fact]
    public async Task Draft_text_is_sent_as_an_agent_text_event_between_the_progress_events()
    {
        GatedPlanningWorkflow workflow = new() { WritesDraftText = true };
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Stream draft text");
        string runId = await StartRunAsync(client, projectId);

        Task<IReadOnlyList<SseItem<string>>> reading = ReadRunItemsUntilClosedAsync(client, projectId, runId);
        workflow.Release();
        IReadOnlyList<SseItem<string>> items = await reading;

        SseItem<string> text = items.Where(item => item.EventType == "agent-text").ShouldHaveSingleItem();
        JsonElement line = JsonSerializer.Deserialize<JsonElement>(text.Data);
        line.GetProperty("stage").GetString().ShouldBe("DesigningBlueprint");
        line.GetProperty("agentName").GetString().ShouldBe("SolutionArchitect");
        line.GetProperty("attempt").GetInt32().ShouldBe(1);
        line.GetProperty("line").GetInt32().ShouldBe(2);
        line.GetProperty("text").GetString().ShouldBe("Use PostgreSQL");
        items.Where(item => item.EventType != "agent-text").ShouldAllBe(item => item.EventType == "progress");
        items[^1].EventType.ShouldBe("progress");
    }

    [Fact]
    public async Task An_external_call_is_sent_as_an_external_call_event_with_only_safe_fields()
    {
        GatedPlanningWorkflow workflow = new() { MakesExternalCall = true };
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Stream external calls");
        string runId = await StartRunAsync(client, projectId);

        Task<IReadOnlyList<SseItem<string>>> reading = ReadRunItemsUntilClosedAsync(client, projectId, runId);
        workflow.Release();
        IReadOnlyList<SseItem<string>> items = await reading;

        List<JsonElement> calls = [.. items.Where(item => item.EventType == "external-call").Select(item => JsonSerializer.Deserialize<JsonElement>(item.Data))];
        calls.Select(call => call.GetProperty("status").GetString()).ShouldBe(["Running", "Done"]);
        JsonElement first = calls[0];
        first.GetProperty("runId").GetString().ShouldBe(runId);
        first.GetProperty("stage").GetString().ShouldBe("DesigningBlueprint");
        first.GetProperty("agentDisplayName").GetString().ShouldBe("Solution Architect");
        first.GetProperty("sourceDisplayName").GetString().ShouldBe("Learn");
        first.GetProperty("toolKind").GetString().ShouldBe("Search");
        first.GetProperty("callNumber").GetInt32().ShouldBe(1);
        first.GetProperty("target").GetString().ShouldBe("azure queue storage");
        foreach (JsonElement call in calls)
        {
            (call.GetProperty("target").GetString() ?? string.Empty).Length.ShouldBeLessThanOrEqualTo(80);
            call.GetRawText().ShouldNotContain("?");
            call.EnumerateObject().Select(property => property.Name).ShouldNotContain(name => name.Contains("key", StringComparison.OrdinalIgnoreCase) || name.Contains("header", StringComparison.OrdinalIgnoreCase) || name.Contains("result", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task Opening_the_stream_of_a_finished_run_gives_its_state_and_ends()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Stream a finished run");

        IReadOnlyList<JsonElement> events = await ReadRunEventsUntilClosedAsync(client, projectId, runId);

        events.ShouldHaveSingleItem().GetProperty("status").GetString().ShouldBe("AwaitingBlueprintReview");
    }

    [Fact]
    public async Task Opening_the_stream_of_an_unknown_run_returns_404_before_any_stream_starts()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Unknown stream");

        HttpResponseMessage response = await client.GetAsync(
            Route($"{RunRoute(projectId, Guid.NewGuid().ToString())}/events"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.RunNotFound");
    }

    [Fact]
    public async Task The_blueprint_is_not_ready_while_the_run_runs_and_unknown_runs_have_none()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Early blueprint");
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage early = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation);
        HttpResponseMessage unknown = await client.GetAsync(
            Route($"{RunRoute(projectId, Guid.NewGuid().ToString())}/blueprint"), Cancellation);

        early.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(early)).GetProperty("code").GetString().ShouldBe("Planning.NoBlueprintYet");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_run_waiting_for_the_review_serves_its_blueprint_with_the_mandated_choice_first()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Read the blueprint");

        HttpResponseMessage response = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement blueprint = await ReadAsync(response);
        blueprint.GetProperty("status").GetString().ShouldBe("AwaitingBlueprintReview");
        blueprint.GetProperty("approvedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement[] choices = [.. blueprint.GetProperty("choices").EnumerateArray()];
        choices.Select(choice => choice.GetProperty("layer").GetString()).ShouldBe(["Database", "Backend"]);
        choices[0].GetProperty("origin").GetString().ShouldBe("Mandated");
        choices[0].GetProperty("evidence").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("documentName").GetString().ShouldBe("spec.md");
    }

    [Fact]
    public async Task The_blueprint_serves_an_architecture_view_with_one_container_per_choice()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Read the architecture");

        JsonElement blueprint = await ReadAsync(await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation));

        JsonElement architecture = blueprint.GetProperty("architecture");
        JsonElement[] containers = [.. architecture.GetProperty("nodes").EnumerateArray()
            .Where(node => node.GetProperty("type").GetString() == "Container")];
        containers.Select(node => node.GetProperty("layer").GetString()).Order().ShouldBe(["Backend", "Database"]);
        architecture.GetProperty("relationships").GetArrayLength().ShouldBe(0);
        architecture.GetProperty("legacy").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task The_blueprint_serves_the_flows_and_the_delivery_group_of_tooling()
    {
        DiagramElementRef customer = new(DiagramElementKind.Person, "Customer");
        DiagramElementRef backend = new(DiagramElementKind.Container, "Backend");
        TechChoice tooling = GatedPlanningWorkflow.Blueprint.Choices[0] with { Layer = "Hosting" };
        TechBlueprint blueprint = GatedPlanningWorkflow.Blueprint with
        {
            Choices = [.. GatedPlanningWorkflow.Blueprint.Choices, tooling with { Kind = ContainerKind.Other }],
            Context = new SystemContext([new ContextPerson("Customer", "Orders", [])], [], [])
            {
                Flows =
                [
                    new SequenceFlow(
                        "Customer opens the app",
                        customer,
                        [new FlowStep(1, customer, backend, "Opens the app", FlowStepKind.Call), new FlowStep(2, backend, customer, "Shows orders", FlowStepKind.Reply)],
                        []),
                ],
            },
        };
        GatedPlanningWorkflow workflow = new() { ReviewBlueprint = blueprint };
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Read the flows");

        JsonElement json = await ReadAsync(await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation));

        JsonElement flows = json.GetProperty("flows");
        flows.GetProperty("madeBeforeFlows").GetBoolean().ShouldBeFalse();
        JsonElement flow = flows.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        flow.GetProperty("participants").EnumerateArray().Select(participant => participant.GetProperty("name").GetString()).ShouldBe(["Customer", "Backend"]);
        flow.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("kind").GetString()).ShouldBe(["Call", "Reply"]);
        JsonElement[] nodes = [.. json.GetProperty("architecture").GetProperty("nodes").EnumerateArray()];
        nodes.Single(node => node.GetProperty("name").GetString() == "Hosting")
            .GetProperty("deliveryGroup").GetString().ShouldBe("HostingAndOps");
        nodes.Where(node => node.GetProperty("name").GetString() != "Hosting")
            .ShouldAllBe(node => node.GetProperty("deliveryGroup").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task The_architecture_view_numbers_its_arrows_with_a_step()
    {
        TechBlueprint blueprint = GatedPlanningWorkflow.Blueprint with
        {
            Context = new SystemContext(
                [],
                [],
                [new Relationship(new DiagramElementRef(DiagramElementKind.Container, "Backend"), new DiagramElementRef(DiagramElementKind.Container, "Database"), "Reads and writes")]),
        };
        GatedPlanningWorkflow workflow = new() { ReviewBlueprint = blueprint };
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Read the architecture");

        JsonElement blueprintJson = await ReadAsync(await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation));

        JsonElement arrow = blueprintJson.GetProperty("architecture").GetProperty("relationships").EnumerateArray().ShouldHaveSingleItem();
        arrow.GetProperty("step").GetInt32().ShouldBe(1);
        arrow.GetProperty("label").GetString().ShouldBe("Reads and writes");
    }

    [Fact]
    public async Task A_run_waiting_for_the_review_serves_the_configured_discussion_limits_and_none_once_approved()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow).WithWebHostBuilder(builder => builder
            .UseSetting("BlueprintChat:MaxTurns", "3")
            .UseSetting("BlueprintChat:MaxMessageCharacters", "300"));
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Discussion limits");

        JsonElement waiting = await ReadAsync(await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation));
        await DecideAsync(client, projectId, runId, new { swaps = Array.Empty<object>() });
        await WaitUntilStatusAsync(client, projectId, runId, "PlanReady");
        JsonElement approved = await ReadAsync(await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation));

        JsonElement limits = waiting.GetProperty("discussionLimits");
        limits.GetProperty("maxTurns").GetInt32().ShouldBe(3);
        limits.GetProperty("maxMessageCharacters").GetInt32().ShouldBe(300);
        approved.GetProperty("discussionLimits").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Approving_the_blueprint_returns_202_and_the_run_ends_approved_with_its_blueprint()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Approve the blueprint");

        HttpResponseMessage response = await DecideAsync(client, projectId, runId, new { swaps = Array.Empty<object>() });
        JsonElement run = await WaitUntilStatusAsync(client, projectId, runId, "PlanReady");
        JsonElement blueprint = await ReadAsync(
            await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation));

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await ReadAsync(response)).RequiredString("runId").ShouldBe(runId);
        run.GetProperty("canRetry").GetBoolean().ShouldBeFalse();
        blueprint.GetProperty("status").GetString().ShouldBe("BlueprintApproved");
        blueprint.GetProperty("approvedAt").ValueKind.ShouldBe(JsonValueKind.String);
        workflow.Decisions.ShouldHaveSingleItem().Swaps.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_swap_is_handed_to_the_workflow_as_the_users_decision()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Swap a choice");

        HttpResponseMessage response = await DecideAsync(client, projectId, runId, new
        {
            swaps = new[] { new { layer = "Backend", technology = "Go", skillName = "Go", mandatedSwapConfirmed = false } },
        });
        await WaitUntilStatusAsync(client, projectId, runId, "PlanReady");

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        workflow.Decisions.ShouldHaveSingleItem().Swaps.ShouldHaveSingleItem().ShouldBe(new ChoiceSwap("Backend", "Go", "Go", false));
    }

    [Fact]
    public async Task Swapping_a_mandated_choice_without_confirmation_returns_400()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Unconfirmed swap");

        HttpResponseMessage response = await DecideAsync(client, projectId, runId, new
        {
            swaps = new[] { new { layer = "Database", technology = "MySQL", skillName = "MySQL", mandatedSwapConfirmed = false } },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.MandatedSwapNotConfirmed");
        workflow.Decisions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Swapping_a_layer_the_blueprint_does_not_have_returns_400()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Unknown layer");

        HttpResponseMessage response = await DecideAsync(client, projectId, runId, new
        {
            swaps = new[] { new { layer = "Messaging", technology = "Kafka", skillName = "Kafka", mandatedSwapConfirmed = false } },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.UnknownBlueprintLayer");
    }

    [Fact]
    public async Task A_swap_with_an_empty_technology_returns_400_with_a_field_error()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, string runId) = await RunWaitingForReviewAsync(client, workflow, "Invalid swap");

        HttpResponseMessage response = await DecideAsync(client, projectId, runId, new
        {
            swaps = new[] { new { layer = "Backend", technology = " ", skillName = "Go", mandatedSwapConfirmed = false } },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").EnumerateObject().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Deciding_on_an_unknown_run_returns_404()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Decide unknown");

        HttpResponseMessage response = await DecideAsync(client, projectId, Guid.NewGuid().ToString(), new { swaps = Array.Empty<object>() });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deciding_on_a_run_that_is_not_waiting_for_the_review_returns_409_and_so_does_a_second_decision()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Decide too early");
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage early = await DecideAsync(client, projectId, runId, new { swaps = Array.Empty<object>() });
        workflow.Release();
        await WaitUntilStatusAsync(client, projectId, runId, "AwaitingBlueprintReview");
        await DecideAsync(client, projectId, runId, new { swaps = Array.Empty<object>() });
        await WaitUntilStatusAsync(client, projectId, runId, "PlanReady");
        HttpResponseMessage again = await DecideAsync(client, projectId, runId, new { swaps = Array.Empty<object>() });

        early.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(early)).GetProperty("code").GetString().ShouldBe("Planning.RunNotAwaitingReview");
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(again)).GetProperty("code").GetString().ShouldBe("Planning.RunNotAwaitingReview");
    }

    [Fact]
    public async Task A_run_that_needs_clarification_ends_with_its_questions_has_no_blueprint_and_does_not_block_a_new_run()
    {
        GatedPlanningWorkflow workflow = new() { AsksForClarification = true };
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Needs clarification");
        string runId = await StartRunAsync(client, projectId);

        workflow.Release();
        JsonElement run = await WaitUntilFinishedAsync(client, projectId, runId);
        HttpResponseMessage blueprint = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/blueprint"), Cancellation);
        HttpResponseMessage evidence = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/evidence"), Cancellation);
        HttpResponseMessage another = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);

        run.GetProperty("status").GetString().ShouldBe("NeedsClarification");
        run.GetProperty("failure").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement clarification = run.GetProperty("clarification");
        clarification.GetProperty("summary").GetString().ShouldBe("A story about heartbreak.");
        clarification.GetProperty("reason").GetString().ShouldBe("DifferentProducts");
        clarification.GetProperty("questions").EnumerateArray().Select(question => question.GetString())
            .ShouldBe(["Which system should be built?", "Who will use it?"]);
        blueprint.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        evidence.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        another.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task A_run_waiting_for_the_review_does_not_block_a_new_run()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        (string projectId, _) = await RunWaitingForReviewAsync(client, workflow, "Review does not block");

        HttpResponseMessage newRun = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);

        newRun.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task A_run_waiting_for_the_review_does_not_block_deleting_a_document_or_the_project()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Delete during review");
        string documentId = await UploadReadyDocumentAsync(client, projectId);
        string runId = await StartRunAsync(client, projectId);
        workflow.Release();
        await WaitUntilStatusAsync(client, projectId, runId, "AwaitingBlueprintReview");

        HttpResponseMessage document = await client.DeleteAsync(Route(DocumentRoute(projectId, documentId)), Cancellation);
        HttpResponseMessage project = await client.DeleteAsync(Route($"{ProjectsRoute}/{projectId}"), Cancellation);

        document.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        project.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Retrying_an_unknown_run_returns_404_and_a_run_that_has_not_failed_returns_409()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Retry too early");
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage unknown = await RetryAsync(client, projectId, Guid.NewGuid().ToString());
        HttpResponseMessage running = await RetryAsync(client, projectId, runId);

        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        running.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(running)).GetProperty("code").GetString().ShouldBe("Planning.RunNotFailed");
    }

    [Fact]
    public async Task A_failed_run_without_a_checkpoint_cannot_be_retried()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Retry without checkpoint");
        string runId = await StartRunAsync(client, projectId);
        workflow.FailRun(runId, FailureCode.ChunksNotAnalysed);
        workflow.Release();

        JsonElement failed = await WaitUntilStatusAsync(client, projectId, runId, "Failed");
        HttpResponseMessage response = await RetryAsync(client, projectId, runId);

        failed.GetProperty("canRetry").GetBoolean().ShouldBeFalse();
        failed.GetProperty("failure").GetProperty("code").GetString().ShouldBe("ChunksNotAnalysed");
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.RunNotResumable");
    }

    [Fact]
    public async Task A_failed_run_with_a_checkpoint_offers_retry_and_a_retry_runs_it_to_the_review()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Retry a run");
        string runId = await StartRunAsync(client, projectId);
        workflow.FailRun(runId, FailureCode.ChunksNotAnalysed);
        workflow.Release();
        await WaitUntilStatusAsync(client, projectId, runId, "Failed");
        await SaveCheckpointAsync(host, runId);

        JsonElement failed = await GetRunAsync(client, projectId, runId);
        HttpResponseMessage response = await RetryAsync(client, projectId, runId);

        failed.GetProperty("canRetry").GetBoolean().ShouldBeTrue();
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await ReadAsync(response)).RequiredString("runId").ShouldBe(runId);
        JsonElement retried = await WaitUntilStatusAsync(client, projectId, runId, "AwaitingBlueprintReview");
        retried.GetProperty("failure").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Deleting_a_document_or_the_project_while_a_run_is_running_returns_409()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Delete during run");
        string documentId = await UploadReadyDocumentAsync(client, projectId);
        await StartRunAsync(client, projectId);

        HttpResponseMessage document = await client.DeleteAsync(Route(DocumentRoute(projectId, documentId)), Cancellation);
        HttpResponseMessage project = await client.DeleteAsync(Route($"{ProjectsRoute}/{projectId}"), Cancellation);

        document.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(document)).GetProperty("code").GetString().ShouldBe("Planning.DocumentInActiveRun");
        project.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(project)).GetProperty("code").GetString().ShouldBe("Planning.ProjectHasActiveRun");
    }

    [Fact]
    public async Task A_run_started_without_a_body_uses_the_entire_pool()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope default");

        string runId = await StartRunAsync(client, projectId);

        JsonElement scope = (await GetRunAsync(client, projectId, runId)).GetProperty("scope");
        scope.GetProperty("mode").GetString().ShouldBe("EntirePool");
        scope.GetProperty("teamIds").GetArrayLength().ShouldBe(0);
        scope.GetProperty("teamNames").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task A_run_started_for_the_best_technology_keeps_that_scope()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope best technology");

        HttpResponseMessage response = await StartWithScopeAsync(client, projectId, new { mode = "BestTechnology" });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string runId = (await ReadAsync(response)).RequiredString("runId");
        (await GetRunAsync(client, projectId, runId)).GetProperty("scope").GetProperty("mode").GetString().ShouldBe("BestTechnology");
    }

    [Fact]
    public async Task A_run_started_for_a_team_snapshots_the_team_name()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope teams");
        (string teamId, string teamName) = await TeamWithMemberAsync(client, hasMember: true);

        HttpResponseMessage response = await StartWithScopeAsync(client, projectId, new { mode = "Teams", teamIds = new[] { teamId } });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string runId = (await ReadAsync(response)).RequiredString("runId");
        JsonElement scope = (await GetRunAsync(client, projectId, runId)).GetProperty("scope");
        scope.GetProperty("mode").GetString().ShouldBe("Teams");
        scope.GetProperty("teamIds").EnumerateArray().Select(id => id.GetString()).ShouldBe([teamId]);
        scope.GetProperty("teamNames").EnumerateArray().Select(name => name.GetString()).ShouldBe([teamName]);
    }

    [Fact]
    public async Task A_team_without_members_returns_422_and_starts_no_run()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope empty team");
        (string teamId, _) = await TeamWithMemberAsync(client, hasMember: false);

        HttpResponseMessage response = await StartWithScopeAsync(client, projectId, new { mode = "Teams", teamIds = new[] { teamId } });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.ScopeHasNoMembers");
    }

    [Fact]
    public async Task A_bad_mode_or_missing_teams_or_an_unknown_team_return_400()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope invalid");

        (await StartWithScopeAsync(client, projectId, new { mode = "Everything" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StartWithScopeAsync(client, projectId, new { mode = "Teams", teamIds = Array.Empty<string>() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StartWithScopeAsync(client, projectId, new { mode = "Teams", teamIds = new[] { Guid.NewGuid().ToString() } })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("EntirePool,Teams")]
    public async Task A_numeric_or_combined_mode_returns_400_with_the_mode_code(string mode)
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope numeric mode");

        HttpResponseMessage response = await StartWithScopeAsync(client, projectId, new { mode });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("mode").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task An_empty_team_id_returns_400_not_500()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope empty id");

        HttpResponseMessage response = await StartWithScopeAsync(client, projectId, new { mode = "Teams", teamIds = new[] { Guid.Empty.ToString() } });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("teamIds").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task More_teams_than_a_run_can_pick_returns_400()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Scope too many teams");
        string[] teamIds = [.. Enumerable.Range(0, PlanForge.Domain.ResourcePool.ResourcePoolLimits.MaxTeamsPerPlanningRun + 1).Select(_ => Guid.NewGuid().ToString())];

        HttpResponseMessage response = await StartWithScopeAsync(client, projectId, new { mode = "Teams", teamIds });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("teamIds").GetArrayLength().ShouldBeGreaterThan(0);
    }

    // The real worker runs against a fake workflow, so no LLM is needed and the test decides when a run finishes.
    private WebApplicationFactory<Program> HostWith(GatedPlanningWorkflow workflow) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlanningWorkflow>();
            services.AddSingleton<IPlanningWorkflow>(workflow);
        }));

    private static Task<HttpResponseMessage> StartWithScopeAsync(HttpClient client, string projectId, object body) =>
        client.PostAsJsonAsync(Route(RunsRoute(projectId)), body, Cancellation);

    private static async Task<(string TeamId, string TeamName)> TeamWithMemberAsync(HttpClient client, bool hasMember)
    {
        string teamName = $"Scope {Guid.NewGuid().ToString("N")[..12]}";
        HttpResponseMessage team = await client.PostAsJsonAsync(Route("/api/resource-pool/teams"), new { name = teamName }, Cancellation);
        team.StatusCode.ShouldBe(HttpStatusCode.Created);
        string teamId = (await ReadAsync(team)).RequiredString("id");
        if (hasMember)
        {
            var member = new { name = "Scoped Member", weeklyCapacityHours = (decimal?)null, teamId, skills = new[] { new { name = "C#", proficiency = 4 } } };
            (await client.PostAsJsonAsync(Route("/api/resource-pool/members"), member, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        return (teamId, teamName);
    }

    private static async Task<string> UploadReadyDocumentAsync(HttpClient client, string projectId)
    {
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", Markdown);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
        return documentId;
    }

    private static async Task<string> ProjectWithReadyDocumentAsync(HttpClient client, string name)
    {
        string projectId = await CreateProjectAsync(client, name);
        await UploadReadyDocumentAsync(client, projectId);
        return projectId;
    }

    private static async Task<string> StartRunAsync(HttpClient client, string projectId)
    {
        HttpResponseMessage response = await client.PostAsync(Route(RunsRoute(projectId)), content: null, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return (await ReadAsync(response)).RequiredString("runId");
    }

    private static async Task<JsonElement> GetRunAsync(HttpClient client, string projectId, string runId)
    {
        HttpResponseMessage response = await client.GetAsync(Route(RunRoute(projectId, runId)), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadAsync(response);
    }

    private static async Task<(string ProjectId, string RunId)> RunWaitingForReviewAsync(
        HttpClient client, GatedPlanningWorkflow workflow, string projectName)
    {
        string projectId = await ProjectWithReadyDocumentAsync(client, projectName);
        string runId = await StartRunAsync(client, projectId);
        workflow.Release();
        await WaitUntilStatusAsync(client, projectId, runId, "AwaitingBlueprintReview");
        return (projectId, runId);
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, string projectId, string runId, object decision) =>
        client.PostAsJsonAsync(Route($"{RunRoute(projectId, runId)}/blueprint-decision"), decision, Cancellation);

    private static Task<HttpResponseMessage> RetryAsync(HttpClient client, string projectId, string runId) =>
        client.PostAsync(Route($"{RunRoute(projectId, runId)}/retry"), content: null, Cancellation);

    private static async Task SaveCheckpointAsync(WebApplicationFactory<Program> host, string runId)
    {
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IPlanningCheckpointStore store = scope.ServiceProvider.GetRequiredService<IPlanningCheckpointStore>();
        WorkflowCheckpointRecord checkpoint = new("checkpoint-1", null, JsonSerializer.SerializeToElement(new { }), _savedAt);

        await store.SaveAsync(new LibraryRunId(Guid.Parse(runId)), checkpoint, Cancellation);
    }

    private static async Task<IReadOnlyList<SseItem<string>>> ReadRunItemsUntilClosedAsync(
        HttpClient client, string projectId, string runId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        List<SseItem<string>> items = [];
        await using Stream stream = await client.GetStreamAsync(Route($"{RunRoute(projectId, runId)}/events"), timeout.Token);

        await foreach (SseItem<string> item in SseParser.Create(stream).EnumerateAsync(timeout.Token))
        {
            items.Add(item);
        }

        return items;
    }

    private static async Task<IReadOnlyList<JsonElement>> ReadRunEventsUntilClosedAsync(
        HttpClient client, string projectId, string runId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        List<JsonElement> events = [];
        await using Stream stream = await client.GetStreamAsync(Route($"{RunRoute(projectId, runId)}/events"), timeout.Token);

        await foreach (SseItem<string> item in SseParser.Create(stream).EnumerateAsync(timeout.Token))
        {
            item.EventType.ShouldBe("progress");
            events.Add(JsonSerializer.Deserialize<JsonElement>(item.Data));
        }

        return events;
    }

    private static async Task<JsonElement> WaitUntilStatusAsync(HttpClient client, string projectId, string runId, string status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        while (true)
        {
            JsonElement run = await GetRunAsync(client, projectId, runId);
            if (run.GetProperty("status").GetString() == status)
            {
                return run;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }

    private static async Task<JsonElement> WaitUntilFinishedAsync(HttpClient client, string projectId, string runId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(_runTimeout);
        while (true)
        {
            JsonElement run = await GetRunAsync(client, projectId, runId);
            if (run.GetProperty("status").GetString() != "Running")
            {
                return run;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}

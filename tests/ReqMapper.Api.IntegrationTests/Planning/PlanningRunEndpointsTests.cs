using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReqMapper.Agents.Abstractions.Planning;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Planning;

public sealed class PlanningRunEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Markdown = "# Data\n\nUse PostgreSQL.\n\n## Billing\n\nInvoices are sent monthly.\n";
    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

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
    public async Task The_evidence_of_a_run_that_has_not_completed_returns_409()
    {
        using WebApplicationFactory<Program> host = HostWith(new GatedPlanningWorkflow());
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Early evidence");
        string runId = await StartRunAsync(client, projectId);

        HttpResponseMessage response = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/evidence"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Planning.RunNotCompleted");
    }

    [Fact]
    public async Task A_completed_run_shows_its_progress_and_serves_its_evidence()
    {
        GatedPlanningWorkflow workflow = new();
        using WebApplicationFactory<Program> host = HostWith(workflow);
        using HttpClient client = host.CreateClient();
        string projectId = await ProjectWithReadyDocumentAsync(client, "Complete a run");
        string runId = await StartRunAsync(client, projectId);

        workflow.Release();
        JsonElement run = await WaitUntilFinishedAsync(client, projectId, runId);
        HttpResponseMessage response = await client.GetAsync(Route($"{RunRoute(projectId, runId)}/evidence"), Cancellation);

        run.GetProperty("status").GetString().ShouldBe("Completed");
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

    // The real worker runs against a fake workflow, so no LLM is needed and the test decides when a run finishes.
    private WebApplicationFactory<Program> HostWith(GatedPlanningWorkflow workflow) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlanningWorkflow>();
            services.AddSingleton<IPlanningWorkflow>(workflow);
        }));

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

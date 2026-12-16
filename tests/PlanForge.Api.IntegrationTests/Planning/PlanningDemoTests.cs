using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Planning;

/// <summary>
/// The demo of backlog item 4b from the outside: the committed sample PDF goes through intake and a planning run
/// (real workflow, real quote checks, fake model), and the evidence endpoint names the implicit mandate and its page.
/// </summary>
public sealed class PlanningDemoTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string SampleFile = "harbourview-library-requirements.pdf";

    private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task The_sample_document_with_an_implicit_mandate_yields_that_technology_as_mandated_with_its_quote_and_page()
    {
        using WebApplicationFactory<Program> host = HostWithFakeAnalyst();
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Demo sample");
        string documentId = await UploadSampleAsync(client, projectId);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
        string runId = await StartRunAsync(client, projectId);

        await WaitUntilAwaitingReviewAsync(client, projectId, runId);
        JsonElement digest = await ReadAsync(await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/planning-runs/{runId}/evidence"), Cancellation));

        JsonElement technology = digest.GetProperty("technologies").EnumerateArray().ShouldHaveSingleItem();
        technology.GetProperty("technology").GetString().ShouldBe("Azure");
        technology.GetProperty("stance").GetString().ShouldBe("Mandated");
        int evidenceId = technology.GetProperty("evidenceIds").EnumerateArray().ShouldHaveSingleItem().GetInt32();
        JsonElement evidence = digest.GetProperty("evidence").EnumerateArray().Single(item => item.GetProperty("id").GetInt32() == evidenceId);
        evidence.GetProperty("quote").GetString().ShouldBe(ImplicitMandateChatClient.MandateSentence);
        evidence.GetProperty("pageNumber").GetInt32().ShouldBe(2);
        evidence.GetProperty("documentName").GetString().ShouldBe(SampleFile);
        digest.GetProperty("chunksAnalysed").GetInt32().ShouldBe(1); // The default budget merges the three pages into one chunk; the page still comes from its section.
    }

    [Fact]
    public async Task Of_many_simultaneous_starts_for_one_project_exactly_one_is_accepted_and_the_others_get_409()
    {
        using WebApplicationFactory<Program> host = HostWithFakeAnalyst();
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Racing starts");
        await ReadProgressUntilClosedAsync(client, projectId, await UploadSampleAsync(client, projectId));
        const int Starts = 8;

        HttpResponseMessage[] responses = await Task.WhenAll(Enumerable.Range(0, Starts).Select(_ =>
            client.PostAsync(Route($"{ProjectsRoute}/{projectId}/planning-runs"), content: null, Cancellation)));

        responses.Count(response => response.StatusCode == HttpStatusCode.Accepted).ShouldBe(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.Conflict).ShouldBe(Starts - 1);
    }

    private WebApplicationFactory<Program> HostWithFakeAnalyst() =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(new ImplicitMandateChatClient());
            });
        });

    private static async Task<string> UploadSampleAsync(HttpClient client, string projectId)
    {
        byte[] pdf = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Samples", SampleFile), Cancellation);
        HttpResponseMessage response = await UploadAsync(client, projectId, SampleFile, pdf);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await ReadAsync(response)).RequiredString("id");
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
        timeout.CancelAfter(_runTimeout);
        while (true)
        {
            HttpResponseMessage response = await client.GetAsync(Route($"{ProjectsRoute}/{projectId}/planning-runs/{runId}"), timeout.Token);
            JsonElement run = await ReadAsync(response);
            string status = run.GetProperty("status").GetString() ?? string.Empty;
            status.ShouldNotBe("Failed", run.GetProperty("failure").ToString());
            if (status == "AwaitingBlueprintReview")
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}

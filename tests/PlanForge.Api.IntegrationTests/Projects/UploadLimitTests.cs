using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Projects;

/// <summary>
/// Runs the API with a 1 KB upload limit, its own database and its own empty documents folder. Every host here
/// runs start-up recovery, so none may share a database or data folder with a host that has documents in flight.
/// </summary>
public sealed class UploadLimitTests : IAsyncLifetime, IDisposable
{
    private const int LimitBytes = 1024;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"planforge_limit_{Guid.NewGuid():N}");

    private readonly PlanForgeApiFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.InitializeAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private WebApplicationFactory<Program> SmallLimitHost() => _factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Ingestion:MaxFileBytes", LimitBytes.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Ingestion:DataFolder", _folder);
    });

    private string DocumentsFolder => Path.Combine(_folder, "documents");

    private int StoredFileCount =>
        Directory.Exists(DocumentsFolder) ? Directory.GetFiles(DocumentsFolder).Length : 0;

    private static async Task<int> DocumentCountAsync(HttpClient client, string projectId)
    {
        JsonElement project = await client.GetFromJsonAsync<JsonElement>(Route($"{ProjectsRoute}/{projectId}"), Cancellation);
        return project.GetProperty("documents").GetArrayLength();
    }

    private static async Task AssertTooLargeAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("Documents.TooLarge");
        problem.GetProperty("detail").GetString().ShouldNotBeNull().ShouldContain("Split it into smaller documents.");
    }

    [Fact]
    public async Task A_file_over_the_limit_with_a_declared_length_returns_413_and_leaves_no_document()
    {
        using WebApplicationFactory<Program> host = SmallLimitHost();
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Declared length");

        HttpResponseMessage response = await UploadAsync(client, projectId, "big.md", new byte[LimitBytes + 1]);

        await AssertTooLargeAsync(response);
        (await DocumentCountAsync(client, projectId)).ShouldBe(0);
        StoredFileCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_file_over_the_limit_without_a_declared_length_returns_413_and_leaves_no_document()
    {
        using WebApplicationFactory<Program> host = SmallLimitHost();
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Unknown length");

        HttpResponseMessage response = await UploadAsync(
            client, projectId, "big.md", new UnknownLengthContent(new byte[LimitBytes + 1]));

        await AssertTooLargeAsync(response);
        (await DocumentCountAsync(client, projectId)).ShouldBe(0);
        StoredFileCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_file_exactly_at_the_limit_is_accepted()
    {
        using WebApplicationFactory<Program> host = SmallLimitHost();
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "At the limit");

        HttpResponseMessage response = await UploadAsync(client, projectId, "exact.txt", new byte[LimitBytes]);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    /// <summary>A body whose length the client does not announce, as a chunked upload would be.</summary>
    private sealed class UnknownLengthContent(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(bytes).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}

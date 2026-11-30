using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Projects;

public sealed class DocumentEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Markdown = "# Login\n\nUsers sign in with a password.\n\n## Reset\n\nUsers can reset it by e-mail.\n";
    private static readonly string[] _stagesInOrder = ["Queued", "Checking", "Extracting", "Chunking", "Ready"];

    private static string[] ErrorsAt(JsonElement problem, string key) =>
        [.. problem.GetProperty("errors").GetProperty(key).EnumerateArray().Select(message => message.GetString().ShouldNotBeNull())];

    private static int FileCount(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder).Length : 0;

    // About 20 MB of Markdown with a heading every few kilobytes, so the chunker has real structure to follow.
    private static byte[] GenerateLargeMarkdown()
    {
        const int TargetBytes = 20 * 1024 * 1024;
        var builder = new StringBuilder(TargetBytes + 4096);
        string paragraph = string.Concat(Enumerable.Repeat("The system shall record every change. ", 20));
        for (int section = 0; builder.Length < TargetBytes; section++)
        {
            builder.Append("## Section ").Append(section).Append('\n');
            for (int line = 0; line < 4; line++)
            {
                builder.Append(paragraph).Append('\n');
            }
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static async Task<JsonElement> GetDocumentAsync(HttpClient client, string projectId, string documentId) =>
        await client.GetFromJsonAsync<JsonElement>(Route(DocumentRoute(projectId, documentId)), Cancellation);

    [Fact]
    public async Task An_uploaded_markdown_file_is_accepted_and_reaches_ready_with_a_chunk_count()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Upload project");

        HttpResponseMessage response = await UploadAsync(client, projectId, "spec.md", Encoding.UTF8.GetBytes(Markdown));

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        JsonElement accepted = await ReadAsync(response);
        string documentId = accepted.RequiredString("id");
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldEndWith(DocumentRoute(projectId, documentId));
        accepted.GetProperty("fileName").GetString().ShouldBe("spec.md");
        accepted.GetProperty("source").GetString().ShouldBe("Uploaded");

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);

        events[^1].GetProperty("status").GetString().ShouldBe("Ready");
        events[^1].GetProperty("chunkCount").GetInt32().ShouldBeGreaterThan(0);
        JsonElement ready = await GetDocumentAsync(client, projectId, documentId);
        ready.GetProperty("status").GetString().ShouldBe("Ready");
        ready.GetProperty("format").GetString().ShouldBe("Markdown");
        ready.GetProperty("chunkCount").GetInt32().ShouldBe(events[^1].GetProperty("chunkCount").GetInt32());
        File.Exists(Path.Combine(factory.DocumentsFolder, documentId)).ShouldBeTrue();
    }

    [Fact]
    public async Task Pasted_text_is_accepted_as_a_pasted_document_and_reaches_ready()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Paste project");

        HttpResponseMessage response = await PasteAsync(client, projectId, Markdown);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        JsonElement accepted = await ReadAsync(response);
        accepted.GetProperty("fileName").GetString().ShouldBe("Pasted text");
        accepted.GetProperty("source").GetString().ShouldBe("Pasted");
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(
            client, projectId, accepted.RequiredString("id"));
        events[^1].GetProperty("status").GetString().ShouldBe("Ready");
        events[^1].GetProperty("chunkCount").GetInt32().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task A_project_lists_its_documents_oldest_first()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Order project");
        string first = await UploadAcceptedAsync(client, projectId, "first.md", Markdown);
        string second = await UploadAcceptedAsync(client, projectId, "second.md", Markdown);

        JsonElement project = await client.GetFromJsonAsync<JsonElement>(Route($"{ProjectsRoute}/{projectId}"), Cancellation);

        project.GetProperty("documents").EnumerateArray().Select(document => document.GetProperty("id").GetString())
            .ShouldBe([first, second]);
        await ReadProgressUntilClosedAsync(client, projectId, first);
        await ReadProgressUntilClosedAsync(client, projectId, second);
    }

    [Fact]
    public async Task An_empty_upload_returns_400_with_a_content_message_and_leaves_no_document()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Empty project");
        int filesBefore = FileCount(factory.DocumentsFolder);

        HttpResponseMessage response = await UploadAsync(client, projectId, "empty.md", []);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "content").ShouldBe(["The document is empty."]);
        JsonElement project = await client.GetFromJsonAsync<JsonElement>(Route($"{ProjectsRoute}/{projectId}"), Cancellation);
        project.GetProperty("documents").GetArrayLength().ShouldBe(0);
        FileCount(factory.DocumentsFolder).ShouldBe(filesBefore);
    }

    [Fact]
    public async Task An_empty_paste_returns_400()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Empty paste project");

        HttpResponseMessage response = await PasteAsync(client, projectId, string.Empty);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "content").ShouldBe(["The document is empty."]);
    }

    [Fact]
    public async Task Uploading_to_an_unknown_project_returns_404()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await UploadAsync(client, Guid.NewGuid().ToString(), "x.md", Encoding.UTF8.GetBytes(Markdown));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Projects.ProjectNotFound");
    }

    [Fact]
    public async Task An_unknown_document_gives_404_for_read_delete_and_the_stream()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Missing document project");
        string route = DocumentRoute(projectId, Guid.NewGuid().ToString());

        HttpResponseMessage read = await client.GetAsync(Route(route), Cancellation);
        HttpResponseMessage delete = await client.DeleteAsync(Route(route), Cancellation);
        HttpResponseMessage stream = await client.GetAsync(Route($"{route}/events"), Cancellation);

        foreach (HttpResponseMessage response in new[] { read, delete, stream })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await ReadAsync(response)).GetProperty("code").GetString().ShouldBe("Documents.DocumentNotFound");
        }
    }

    [Theory]
    [InlineData("scan.pdf", "%PDF-1.7 not text")]
    [InlineData("notes.txt", "%PDF-1.7 a pdf named txt")]
    [InlineData("data.csv", "a,b,c")]
    public async Task A_file_of_an_unsupported_type_fails_with_the_accepted_types_in_the_message(string fileName, string content)
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Unsupported project");
        string documentId = await UploadAcceptedAsync(client, projectId, fileName, content);

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);

        JsonElement last = events[^1];
        last.GetProperty("status").GetString().ShouldBe("Failed");
        last.GetProperty("failure").GetProperty("code").GetString().ShouldBe("Documents.UnsupportedType");
        last.GetProperty("failure").GetProperty("message").GetString().ShouldNotBeNull().ShouldContain(".txt, .md");
        JsonElement failed = await GetDocumentAsync(client, projectId, documentId);
        failed.GetProperty("failure").GetProperty("code").GetString().ShouldBe("Documents.UnsupportedType");
    }

    [Fact]
    public async Task A_20_MB_file_is_accepted_at_once_and_its_stages_arrive_in_order_with_a_rising_percent()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Large project");

        HttpResponseMessage response = await UploadAsync(client, projectId, "large.md", GenerateLargeMarkdown());

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        JsonElement accepted = await ReadAsync(response);
        accepted.GetProperty("status").GetString().ShouldBe("Queued");
        string documentId = accepted.RequiredString("id");

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);

        string[] statuses = [.. events.Select(progress => progress.RequiredString("status")).Distinct()];
        statuses.ShouldBe(_stagesInOrder.Where(statuses.Contains).ToArray());
        statuses[^1].ShouldBe("Ready");
        statuses.ShouldContain("Extracting");
        int[] percents = [.. events
            .Where(progress => progress.GetProperty("percent").ValueKind == JsonValueKind.Number)
            .Select(progress => progress.GetProperty("percent").GetInt32())];
        percents.Distinct().Count().ShouldBeGreaterThan(1);
        percents.ShouldBe(percents.Order());
        events[^1].GetProperty("chunkCount").GetInt32().ShouldBeInRange(1, 500);
    }

    [Fact]
    public async Task Deleting_a_document_while_it_is_processing_stops_it_and_returns_204()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Delete while processing");
        HttpResponseMessage response = await UploadAsync(client, projectId, "large.md", GenerateLargeMarkdown());
        string documentId = (await ReadAsync(response)).RequiredString("id");
        await ReadProgressUntilStatusAsync(client, projectId, documentId, "Extracting");

        HttpResponseMessage deleted = await client.DeleteAsync(Route(DocumentRoute(projectId, documentId)), Cancellation);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync(Route(DocumentRoute(projectId, documentId)), Cancellation))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        File.Exists(Path.Combine(factory.DocumentsFolder, documentId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_a_ready_document_returns_204_and_removes_its_file()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Delete ready");
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", Markdown);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);

        HttpResponseMessage deleted = await client.DeleteAsync(Route(DocumentRoute(projectId, documentId)), Cancellation);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        File.Exists(Path.Combine(factory.DocumentsFolder, documentId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_a_project_with_a_ready_document_removes_the_document_and_its_file()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Delete project");
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", Markdown);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);

        HttpResponseMessage deleted = await client.DeleteAsync(Route($"{ProjectsRoute}/{projectId}"), Cancellation);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync(Route(DocumentRoute(projectId, documentId)), Cancellation))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        File.Exists(Path.Combine(factory.DocumentsFolder, documentId)).ShouldBeFalse();
    }

    [Fact]
    public async Task The_stream_of_a_finished_document_sends_one_snapshot_and_closes()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Late subscriber");
        string documentId = await UploadAcceptedAsync(client, projectId, "spec.md", Markdown);
        await ReadProgressUntilClosedAsync(client, projectId, documentId);

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);

        events.Count.ShouldBe(1);
        events[0].GetProperty("status").GetString().ShouldBe("Ready");
        events[0].GetProperty("documentId").GetString().ShouldBe(documentId);
    }
}

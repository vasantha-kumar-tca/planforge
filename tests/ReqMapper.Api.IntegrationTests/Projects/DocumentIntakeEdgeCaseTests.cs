using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Projects;

/// <summary>Hostile or unusual input and operator limits, seen from the outside (AC7, AC8, AC9, AC10, AC11).</summary>
public sealed class DocumentIntakeEdgeCaseTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string Markdown = "# Login\n\nUsers sign in with a password.\n";
    private const int MaxProcessingAttemptsInTests = 3; // the default in appsettings.json

    private static async Task<JsonElement> FailedStateAsync(HttpClient client, string projectId, string documentId)
    {
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Failed");

        return events[^1].GetProperty("failure");
    }

    private static async Task<string> UploadBytesAsync(HttpClient client, string projectId, string fileName, byte[] bytes)
    {
        HttpResponseMessage response = await UploadAsync(client, projectId, fileName, bytes);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await ReadAsync(response)).RequiredString("id");
    }

    [Fact]
    public async Task A_file_that_is_not_utf8_fails_with_the_save_as_utf8_message()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Latin-1 project");
        byte[] latin1 = [.. "# Caf"u8, 0xE9, .. " requirements\n\nThe caf"u8, 0xE9, .. " opens at nine.\n"u8];

        string documentId = await UploadBytesAsync(client, projectId, "cafe.md", latin1);

        JsonElement failure = await FailedStateAsync(client, projectId, documentId);
        failure.GetProperty("code").GetString().ShouldBe("Documents.NotUtf8Text");
        failure.GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("UTF-8");
    }

    [Fact]
    public async Task A_utf8_file_with_a_byte_order_mark_is_processed_to_ready()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "BOM project");
        byte[] withBom = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Markdown)];

        string documentId = await UploadBytesAsync(client, projectId, "bom.md", withBom);

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Ready");
    }

    [Theory]
    [InlineData("binary.txt", new byte[] { 0x41, 0x00, 0x42, 0x00 })]
    [InlineData("package.md", new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00 })]
    [InlineData("legacy.txt", new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1 })]
    public async Task A_binary_file_with_a_text_name_fails_as_an_unsupported_type(string fileName, byte[] bytes)
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Binary project");

        string documentId = await UploadBytesAsync(client, projectId, fileName, bytes);

        JsonElement failure = await FailedStateAsync(client, projectId, documentId);
        failure.GetProperty("code").GetString().ShouldBe("Documents.UnsupportedType");
        failure.GetProperty("message").GetString().ShouldNotBeNull().ShouldContain(".txt, .md");
    }

    [Fact]
    public async Task A_whitespace_only_document_fails_with_no_text()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Blank project");

        string documentId = await UploadBytesAsync(client, projectId, "blank.md", Encoding.UTF8.GetBytes("  \n\n \t\n"));

        (await FailedStateAsync(client, projectId, documentId))
            .GetProperty("code").GetString().ShouldBe("Documents.NoText");
    }

    [Fact]
    public async Task A_file_name_with_path_segments_and_bidi_and_control_characters_is_shown_cleaned()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Hostile name project");
        const string Hostile = "..\\..\\evil‮fdp.\u0007md";

        HttpResponseMessage response = await UploadAsync(client, projectId, Hostile, Encoding.UTF8.GetBytes(Markdown));

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        JsonElement accepted = await ReadAsync(response);
        accepted.GetProperty("fileName").GetString().ShouldBe("evilfdp.md");
        string documentId = accepted.RequiredString("id");
        await ReadProgressUntilClosedAsync(client, projectId, documentId);
        File.Exists(Path.Combine(factory.DocumentsFolder, documentId)).ShouldBeTrue();
        Directory.GetFiles(factory.DocumentsFolder).Select(Path.GetFileName).ShouldAllBe(name => IsGuid(name));
    }

    [Fact]
    public async Task A_document_needing_more_chunks_than_the_limit_fails_and_keeps_no_chunks()
    {
        await using ReqMapperApiFactory isolated = await StartIsolatedFactoryAsync();
        using WebApplicationFactory<Program> host = isolated.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Ingestion:MaxChunksPerDocument", "2");
            builder.UseSetting("Ingestion:ChunkCharacterBudget", "400");
            builder.UseSetting("Ingestion:ChunkOverlapCharacters", "20");
        });
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Chunk cap project");
        string text = string.Concat(Enumerable.Range(0, 10).Select(i => $"## Part {i}\n{new string('x', 350)}\n"));

        string documentId = await UploadBytesAsync(client, projectId, "many.md", Encoding.UTF8.GetBytes(text));

        JsonElement failure = await FailedStateAsync(client, projectId, documentId);
        failure.GetProperty("code").GetString().ShouldBe("Documents.TooManyChunks");
        failure.GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("limit is 2");
        JsonElement document = await client.GetFromJsonAsync<JsonElement>(
            Route(DocumentRoute(projectId, documentId)), Cancellation);
        document.GetProperty("chunkCount").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Deleting_a_project_while_its_documents_are_processing_stops_them_and_returns_204()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Delete project in flight");
        string documentId = await UploadBytesAsync(client, projectId, "large.md", LargeMarkdown());
        await ReadProgressUntilStatusAsync(client, projectId, documentId, "Extracting");

        HttpResponseMessage deleted = await client.DeleteAsync(Route($"{ProjectsRoute}/{projectId}"), Cancellation);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync(Route($"{ProjectsRoute}/{projectId}"), Cancellation))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        File.Exists(Path.Combine(factory.DocumentsFolder, documentId)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_document_interrupted_in_extracting_is_processed_to_ready_by_recovery_when_the_host_restarts()
    {
        await using ReqMapperApiFactory isolated = await StartIsolatedFactoryAsync();
        (string projectId, string documentId) = await ProcessSmallDocumentOnFirstHostAsync(isolated);
        await RewindToExtractingAsync(isolated, documentId, attempts: 1);

        using WebApplicationFactory<Program> restartedHost = isolated.WithWebHostBuilder(_ => { });
        using HttpClient client = restartedHost.CreateClient();
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);

        events[^1].GetProperty("status").GetString().ShouldBe("Ready");
        JsonElement document = await client.GetFromJsonAsync<JsonElement>(
            Route(DocumentRoute(projectId, documentId)), Cancellation);
        document.GetProperty("processingAttempts").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task A_document_interrupted_at_the_attempt_limit_is_failed_by_recovery_instead_of_run_again()
    {
        await using ReqMapperApiFactory isolated = await StartIsolatedFactoryAsync();
        (string projectId, string documentId) = await ProcessSmallDocumentOnFirstHostAsync(isolated);
        await RewindToExtractingAsync(isolated, documentId, attempts: MaxProcessingAttemptsInTests);

        using WebApplicationFactory<Program> restartedHost = isolated.WithWebHostBuilder(_ => { });
        using HttpClient client = restartedHost.CreateClient();

        JsonElement failure = await FailedStateAsync(client, projectId, documentId);
        failure.GetProperty("code").GetString().ShouldBe("Documents.ProcessingInterrupted");
        JsonElement document = await client.GetFromJsonAsync<JsonElement>(
            Route(DocumentRoute(projectId, documentId)), Cancellation);
        document.GetProperty("processingAttempts").GetInt32().ShouldBe(MaxProcessingAttemptsInTests);
    }

    /// <summary>
    /// A host of its own, with its own database and data folder. A host that runs recovery at start-up
    /// would otherwise act on the in-flight documents of every other test sharing the class host.
    /// </summary>
    private static async Task<ReqMapperApiFactory> StartIsolatedFactoryAsync()
    {
        var isolated = new ReqMapperApiFactory();
        await isolated.InitializeAsync();

        return isolated;
    }

    /// <summary>Runs one small document to Ready on a first host, then stops that host (which migrated the database).</summary>
    private static async Task<(string ProjectId, string DocumentId)> ProcessSmallDocumentOnFirstHostAsync(
        ReqMapperApiFactory isolated)
    {
        using WebApplicationFactory<Program> firstHost = isolated.WithWebHostBuilder(_ => { });
        using HttpClient client = firstHost.CreateClient();
        string projectId = await CreateProjectAsync(client, "Restart project");
        string documentId = await UploadBytesAsync(client, projectId, "spec.md", Encoding.UTF8.GetBytes(Markdown));
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Ready");

        return (projectId, documentId);
    }

    /// <summary>
    /// Leaves the row as a host that stopped mid-way would: Extracting, with the given attempts and no
    /// result. The stored file stays, which is what recovery re-reads.
    /// </summary>
    private static async Task RewindToExtractingAsync(ReqMapperApiFactory isolated, string documentId, int attempts)
    {
        File.Exists(Path.Combine(isolated.DocumentsFolder, documentId)).ShouldBeTrue();
        await using var connection = new NpgsqlConnection(isolated.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(
            """
            DELETE FROM "DocumentChunks" WHERE "DocumentId" = @id;
            UPDATE "RequirementsDocuments"
            SET "Status" = 'Extracting', "ProcessingAttempts" = @attempts, "ChunkCount" = NULL
            WHERE "Id" = @id;
            """,
            connection);
        command.Parameters.AddWithValue("id", Guid.Parse(documentId));
        command.Parameters.AddWithValue("attempts", attempts);
        (await command.ExecuteNonQueryAsync(Cancellation)).ShouldBeGreaterThan(0);
    }

    private static bool IsGuid(string? name) => Guid.TryParse(name, out _);

    private static byte[] LargeMarkdown()
    {
        string paragraph = string.Concat(Enumerable.Repeat("The system shall record every change. ", 20));
        var builder = new StringBuilder();
        for (int section = 0; builder.Length < 20 * 1024 * 1024; section++)
        {
            builder.Append("## Section ").Append(section).Append('\n').Append(paragraph).Append('\n');
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }
}

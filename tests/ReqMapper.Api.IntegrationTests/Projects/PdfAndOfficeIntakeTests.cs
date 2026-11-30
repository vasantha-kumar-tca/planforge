using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using ReqMapper.Testing.Documents;
using static ReqMapper.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace ReqMapper.Api.IntegrationTests.Projects;

/// <summary>PDF, Word and PowerPoint files seen from the outside: what is read, what fails and why.</summary>
public sealed class PdfAndOfficeIntakeTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private static readonly string[] _stagesInOrder = ["Queued", "Checking", "Extracting", "Chunking", "Ready"];

    private sealed record ChunkRow(string? HeadingPath, int? PageNumber, int? SlideNumber);

    [Fact]
    public async Task A_text_pdf_goes_through_every_stage_with_a_rising_percent_and_its_chunks_carry_page_numbers()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Pdf project");
        string[] pages = [.. Enumerable.Range(1, 40).Select(number => $"Requirement {number}: the system records every change made to an invoice.")];

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "spec.pdf", PdfFixtures.WithTextPages(pages));

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        string[] statuses = [.. events.Select(progress => progress.RequiredString("status")).Distinct()];
        statuses.ShouldBe(_stagesInOrder.Where(statuses.Contains).ToArray());
        statuses.ShouldContain("Checking");
        statuses.ShouldContain("Extracting");
        statuses.ShouldContain("Chunking");
        statuses[^1].ShouldBe("Ready");
        int[] percents = [.. events
            .Where(progress => progress.GetProperty("percent").ValueKind == JsonValueKind.Number)
            .Select(progress => progress.GetProperty("percent").GetInt32())];
        percents.Distinct().Count().ShouldBeGreaterThan(1);
        percents.ShouldBe(percents.Order());
        IReadOnlyList<ChunkRow> chunks = await ReadChunksAsync(documentId);
        chunks.ShouldNotBeEmpty();
        chunks.ShouldAllBe(chunk => chunk.PageNumber != null && chunk.SlideNumber == null);
    }

    [Fact]
    public async Task A_word_document_reaches_ready_and_its_chunks_keep_the_heading_path()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Word project");
        // Each section is long enough that the chunker starts a new chunk at the next heading.
        string longSection = string.Join(' ', Enumerable.Repeat("Invoices are created monthly for every customer account.", 700));
        byte[] docx = WordFixtures.Document(
        [
            WordFixtures.Heading(1, "Billing"),
            WordFixtures.Body(longSection),
            WordFixtures.Heading(2, "Refunds"),
            WordFixtures.Body(longSection),
        ]);

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "spec.docx", docx);

        await AssertReadyAsync(client, projectId, documentId);
        IReadOnlyList<ChunkRow> chunks = await ReadChunksAsync(documentId);
        chunks.ShouldContain(chunk => chunk.HeadingPath == "Billing > Refunds");
        chunks.ShouldAllBe(chunk => chunk.PageNumber == null && chunk.SlideNumber == null);
    }

    [Fact]
    public async Task A_presentation_reaches_ready_and_its_chunks_carry_slide_numbers()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Slides project");
        byte[] pptx = PowerPointFixtures.Presentation(
            new SlideSpec("Login", "Users sign in with a password."),
            new SlideSpec("Billing", "Invoices are created monthly."));

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "deck.pptx", pptx);

        await AssertReadyAsync(client, projectId, documentId);
        IReadOnlyList<ChunkRow> chunks = await ReadChunksAsync(documentId);
        chunks.ShouldNotBeEmpty();
        chunks.ShouldAllBe(chunk => chunk.SlideNumber != null && chunk.PageNumber == null);
    }

    [Theory]
    [InlineData("old.doc")]
    [InlineData("old.ppt")]
    public async Task A_legacy_office_file_fails_with_the_save_as_message(string fileName)
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Legacy project");
        byte[] oleHeader = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

        string documentId = await UploadAcceptedBytesAsync(client, projectId, fileName, oleHeader);

        JsonElement failure = await FailedAsync(client, projectId, documentId);
        failure.GetProperty("code").GetString().ShouldBe("Documents.LegacyOfficeFile");
    }

    [Fact]
    public async Task An_encrypted_pdf_fails_and_keeps_no_chunks()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Encrypted project");

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "locked.pdf", PdfFixtures.EncryptedWithUserPassword());

        (await FailedAsync(client, projectId, documentId)).GetProperty("code").GetString().ShouldBe("Documents.EncryptedPdf");
        (await ReadChunksAsync(documentId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_scanned_pdf_fails_and_keeps_no_chunks()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Scanned project");

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "scan.pdf", PdfFixtures.WithImageOnlyPages(3));

        (await FailedAsync(client, projectId, documentId)).GetProperty("code").GetString().ShouldBe("Documents.ScannedPdf");
        (await ReadChunksAsync(documentId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_pdf_with_only_an_owner_password_is_read_to_ready()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Owner password project");

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "protected.pdf", PdfFixtures.EncryptedWithOwnerPasswordOnly());

        await AssertReadyAsync(client, projectId, documentId);
    }

    [Theory]
    [InlineData("package.docx")]
    [InlineData("sheet.xlsx")]
    public async Task A_zip_that_is_not_word_or_powerpoint_fails_as_an_unsupported_type(string fileName)
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Zip project");

        string documentId = await UploadAcceptedBytesAsync(client, projectId, fileName, PlainZip());

        (await FailedAsync(client, projectId, documentId)).GetProperty("code").GetString().ShouldBe("Documents.UnsupportedType");
    }

    [Fact]
    public async Task A_pdf_named_as_text_is_read_as_a_pdf()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Renamed pdf project");
        byte[] pdf = PdfFixtures.WithTextPages("Users sign in with a password and the session ends after thirty minutes.");

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "notes.txt", pdf);

        await AssertReadyAsync(client, projectId, documentId);
        (await ReadChunksAsync(documentId)).ShouldAllBe(chunk => chunk.PageNumber != null);
    }

    [Fact]
    public async Task A_word_document_named_as_a_presentation_is_read_as_a_word_document()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Renamed docx project");
        byte[] docx = WordFixtures.Document([WordFixtures.Heading(1, "Billing"), WordFixtures.Body("Invoices are monthly.")]);

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "deck.pptx", docx);

        await AssertReadyAsync(client, projectId, documentId);
        (await ReadChunksAsync(documentId)).ShouldContain(chunk => chunk.HeadingPath == "Billing");
    }

    [Fact]
    public async Task A_part_over_the_configured_limit_fails_right_after_checking_before_any_text_is_read()
    {
        await using var isolated = new ReqMapperApiFactory();
        await isolated.InitializeAsync();
        using WebApplicationFactory<Program> host = isolated.WithWebHostBuilder(builder =>
            builder.UseSetting("Ingestion:MaxPackagePartBytes", "1000"));
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Part cap project");
        byte[] docx = WordFixtures.Document(Enumerable.Range(1, 300).Select(number => WordFixtures.Body($"Requirement {number}.")));

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "big.docx", docx);

        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Failed");
        events[^1].GetProperty("failure").GetProperty("code").GetString().ShouldBe("Documents.PackageLimitExceeded");
        events.Select(progress => progress.RequiredString("status")).ShouldNotContain("Extracting");
    }

    [Fact]
    public async Task A_package_with_more_entries_than_the_limit_fails_as_over_the_package_limit()
    {
        await using var isolated = new ReqMapperApiFactory();
        await isolated.InitializeAsync();
        using WebApplicationFactory<Program> host = isolated.WithWebHostBuilder(builder =>
            builder.UseSetting("Ingestion:MaxPackageEntries", "3"));
        using HttpClient client = host.CreateClient();
        string projectId = await CreateProjectAsync(client, "Entry cap project");
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec("One"), new SlideSpec("Two"));

        string documentId = await UploadAcceptedBytesAsync(client, projectId, "many.pptx", pptx);

        (await FailedAsync(client, projectId, documentId)).GetProperty("code").GetString().ShouldBe("Documents.PackageLimitExceeded");
    }

    private static byte[] PlainZip()
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("data.txt").Open());
            writer.Write("hello");
        }

        return buffer.ToArray();
    }

    private static async Task<string> UploadAcceptedBytesAsync(HttpClient client, string projectId, string fileName, byte[] bytes)
    {
        HttpResponseMessage response = await UploadAsync(client, projectId, fileName, bytes);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await ReadAsync(response)).RequiredString("id");
    }

    private static async Task AssertReadyAsync(HttpClient client, string projectId, string documentId)
    {
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Ready", events[^1].ToString());
    }

    private static async Task<JsonElement> FailedAsync(HttpClient client, string projectId, string documentId)
    {
        IReadOnlyList<JsonElement> events = await ReadProgressUntilClosedAsync(client, projectId, documentId);
        events[^1].GetProperty("status").GetString().ShouldBe("Failed");

        return events[^1].GetProperty("failure");
    }

    /// <summary>Chunks are not part of the API yet, so the tests read the stored rows.</summary>
    private async Task<IReadOnlyList<ChunkRow>> ReadChunksAsync(string documentId)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(
            """
            SELECT "HeadingPath", "PageNumber", "SlideNumber" FROM "DocumentChunks"
            WHERE "DocumentId" = @id ORDER BY "Index"
            """,
            connection);
        command.Parameters.AddWithValue("id", Guid.Parse(documentId));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(Cancellation);

        List<ChunkRow> rows = [];
        while (await reader.ReadAsync(Cancellation))
        {
            rows.Add(new ChunkRow(
                await reader.IsDBNullAsync(0, Cancellation) ? null : reader.GetString(0),
                await reader.IsDBNullAsync(1, Cancellation) ? null : reader.GetInt32(1),
                await reader.IsDBNullAsync(2, Cancellation) ? null : reader.GetInt32(2)));
        }

        return rows;
    }
}

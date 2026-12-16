using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Testing.Documents;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Projects;

public sealed class DocumentPreviewEndpointsTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string PdfType = "application/pdf";
    private const string WordType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string UnknownType = "application/octet-stream";

    private static string FileRoute(string projectId, string documentId) => $"{DocumentRoute(projectId, documentId)}/file";

    private static string PreviewRoute(string projectId, string documentId) => $"{DocumentRoute(projectId, documentId)}/preview";

    private async Task<(HttpClient Client, string ProjectId, string DocumentId)> UploadedAsync(string fileName, byte[] bytes)
    {
        HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Preview project");
        HttpResponseMessage response = await UploadAsync(client, projectId, fileName, bytes);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string documentId = (await ReadAsync(response)).RequiredString("id");
        await ReadProgressUntilClosedAsync(client, projectId, documentId);

        return (client, projectId, documentId);
    }

    // A stored document and its file on disk, so a 404 can only come from the owner check.
    private async Task<(string ProjectId, string DocumentId)> SeedDocumentOfAnotherOwnerAsync()
    {
        var owner = new UserId(Guid.NewGuid());
        ProjectDetails details = ProjectDetails.Create("Another owner project", 10).Value;
        var project = Project.Create(owner, details, DateTimeOffset.UnixEpoch);
        var document = RequirementsDocument.Create(
            DocumentId.New(), owner, project.Id, DisplayFileName.Create("secret.pdf"), DocumentSource.Uploaded, 10, DateTimeOffset.UnixEpoch);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlanForgeDbContext>();
        database.Projects.Add(project);
        database.RequirementsDocuments.Add(document);
        await database.SaveChangesAsync(Cancellation);
        await File.WriteAllBytesAsync(
            Path.Combine(factory.DocumentsFolder, document.Id.Value.ToString()), PdfFixtures.WithTextPages("Secret"), Cancellation);

        return (project.Id.Value.ToString(), document.Id.Value.ToString());
    }

    private static async Task<JsonElement> ProblemOfAsync(HttpClient client, string route, HttpStatusCode expected)
    {
        HttpResponseMessage response = await client.GetAsync(Route(route), Cancellation);
        response.StatusCode.ShouldBe(expected);

        return await ReadAsync(response);
    }

    [Fact]
    public async Task A_pdf_is_served_with_its_type_the_download_name_and_every_safety_header()
    {
        byte[] pdf = PdfFixtures.WithTextPages("Users sign in with a password and the session ends after thirty minutes.");
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("spec.pdf", pdf);
        using HttpClient _ = client;

        HttpResponseMessage response = await client.GetAsync(Route(FileRoute(projectId, documentId)), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(PdfType);
        (await response.Content.ReadAsByteArrayAsync(Cancellation)).ShouldBe(pdf);
        string disposition = response.Content.Headers.ContentDisposition.ShouldNotBeNull().ToString();
        disposition.ShouldStartWith("attachment");
        disposition.ShouldContain("filename=spec.pdf");
        disposition.ShouldContain("filename*=UTF-8''spec.pdf");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["default-src 'none'; sandbox"]);
        response.Headers.GetValues("Cache-Control").ShouldBe(["no-store"]);
        response.Headers.GetValues("Cross-Origin-Resource-Policy").ShouldBe(["same-origin"]);
    }

    [Fact]
    public async Task A_word_file_is_served_as_a_word_document()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Body("Hello")]);
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("spec.docx", docx);
        using HttpClient _ = client;

        HttpResponseMessage response = await client.GetAsync(Route(FileRoute(projectId, documentId)), Cancellation);

        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(WordType);
    }

    [Fact]
    public async Task Html_uploaded_as_a_text_file_is_served_as_a_download_never_as_a_page()
    {
        byte[] html = Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>");
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("notes.txt", html);
        using HttpClient _ = client;

        HttpResponseMessage response = await client.GetAsync(Route(FileRoute(projectId, documentId)), Cancellation);

        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(UnknownType);
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["default-src 'none'; sandbox"]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
    }

    [Fact]
    public async Task Pasted_text_downloads_as_pasted_text_dot_txt()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Paste preview project");
        string documentId = (await ReadAsync(await PasteAsync(client, projectId, "# Login\n\nUsers sign in.\n"))).RequiredString("id");
        await ReadProgressUntilClosedAsync(client, projectId, documentId);

        HttpResponseMessage response = await client.GetAsync(Route(FileRoute(projectId, documentId)), Cancellation);

        response.Content.Headers.ContentDisposition.ShouldNotBeNull().ToString().ShouldContain("Pasted%20text.txt");
    }

    [Fact]
    public async Task A_document_of_another_project_is_not_found_in_both_routes()
    {
        (HttpClient client, string _, string documentId) = await UploadedAsync("spec.pdf", PdfFixtures.WithTextPages("Text"));
        using HttpClient _ = client;
        string otherProjectId = await CreateProjectAsync(client, "Other project");

        JsonElement file = await ProblemOfAsync(client, FileRoute(otherProjectId, documentId), HttpStatusCode.NotFound);
        JsonElement preview = await ProblemOfAsync(client, PreviewRoute(otherProjectId, documentId), HttpStatusCode.NotFound);

        file.GetProperty("code").GetString().ShouldBe("Documents.DocumentNotFound");
        preview.GetProperty("code").GetString().ShouldBe("Documents.DocumentNotFound");
    }

    [Fact]
    public async Task A_document_of_another_owner_is_not_found_in_both_routes()
    {
        (string foreignProjectId, string foreignDocumentId) = await SeedDocumentOfAnotherOwnerAsync();
        using HttpClient client = factory.CreateClient();
        string ownProjectId = await CreateProjectAsync(client, "Own project");

        await ProblemOfAsync(client, FileRoute(foreignProjectId, foreignDocumentId), HttpStatusCode.NotFound);
        await ProblemOfAsync(client, PreviewRoute(foreignProjectId, foreignDocumentId), HttpStatusCode.NotFound);
        await ProblemOfAsync(client, FileRoute(ownProjectId, foreignDocumentId), HttpStatusCode.NotFound);
        await ProblemOfAsync(client, PreviewRoute(ownProjectId, foreignDocumentId), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_unknown_document_is_not_found()
    {
        using HttpClient client = factory.CreateClient();
        string projectId = await CreateProjectAsync(client, "Empty project");

        await ProblemOfAsync(client, FileRoute(projectId, Guid.NewGuid().ToString()), HttpStatusCode.NotFound);
        await ProblemOfAsync(client, PreviewRoute(projectId, Guid.NewGuid().ToString()), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_file_deleted_from_disk_answers_file_missing_in_both_routes()
    {
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("spec.pdf", PdfFixtures.WithTextPages("Text"));
        using HttpClient _ = client;
        File.Delete(Path.Combine(factory.DocumentsFolder, documentId));

        JsonElement file = await ProblemOfAsync(client, FileRoute(projectId, documentId), HttpStatusCode.NotFound);
        JsonElement preview = await ProblemOfAsync(client, PreviewRoute(projectId, documentId), HttpStatusCode.NotFound);

        file.GetProperty("code").GetString().ShouldBe("Documents.FileMissing");
        preview.GetProperty("code").GetString().ShouldBe("Documents.FileMissing");
    }

    [Fact]
    public async Task A_pdf_preview_names_the_kind_and_carries_no_content()
    {
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("spec.pdf", PdfFixtures.WithTextPages("Text"));
        using HttpClient _ = client;

        JsonElement preview = await client.GetFromJsonAsync<JsonElement>(Route(PreviewRoute(projectId, documentId)), Cancellation);

        preview.GetProperty("kind").GetString().ShouldBe("Pdf");
        preview.GetProperty("fileName").GetString().ShouldBe("spec.pdf");
        preview.GetProperty("word").ValueKind.ShouldBe(JsonValueKind.Null);
        preview.GetProperty("text").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task A_word_preview_lists_headings_paragraphs_and_tables_in_order()
    {
        byte[] docx = WordFixtures.Document(
            [WordFixtures.Heading(1, "Billing"), WordFixtures.Body("Monthly."), WordFixtures.TableWithHeader(["Role", "Hours"], ["Dev", "40"])]);
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("spec.docx", docx);
        using HttpClient _ = client;

        JsonElement preview = await client.GetFromJsonAsync<JsonElement>(Route(PreviewRoute(projectId, documentId)), Cancellation);

        preview.GetProperty("kind").GetString().ShouldBe("Word");
        JsonElement word = preview.GetProperty("word");
        word.GetProperty("isTruncated").GetBoolean().ShouldBeFalse();
        JsonElement[] blocks = [.. word.GetProperty("blocks").EnumerateArray()];
        blocks.Select(block => block.GetProperty("kind").GetString()).ShouldBe(["Heading", "Paragraph", "Table"]);
        blocks[0].GetProperty("text").GetString().ShouldBe("Billing");
        blocks[0].GetProperty("level").GetInt32().ShouldBe(1);
        blocks[2].GetProperty("hasHeaderRow").GetBoolean().ShouldBeTrue();
        blocks[2].GetProperty("rows")[1][0].GetString().ShouldBe("Dev");
    }

    [Fact]
    public async Task A_text_preview_returns_markup_verbatim()
    {
        const string Script = "<script>alert(1)</script>";
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("notes.txt", Encoding.UTF8.GetBytes(Script));
        using HttpClient _ = client;

        JsonElement preview = await client.GetFromJsonAsync<JsonElement>(Route(PreviewRoute(projectId, documentId)), Cancellation);

        preview.GetProperty("kind").GetString().ShouldBe("Text");
        preview.GetProperty("text").GetProperty("text").GetString().ShouldBe(Script);
        preview.GetProperty("text").GetProperty("isTruncated").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task A_powerpoint_file_cannot_be_previewed_but_can_still_be_downloaded()
    {
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec("Title", ["Point"]));
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("deck.pptx", pptx);
        using HttpClient _ = client;

        JsonElement problem = await ProblemOfAsync(client, PreviewRoute(projectId, documentId), HttpStatusCode.UnprocessableEntity);
        HttpResponseMessage file = await client.GetAsync(Route(FileRoute(projectId, documentId)), Cancellation);

        problem.GetProperty("code").GetString().ShouldBe("Documents.PreviewNotSupported");
        file.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_word_file_that_cannot_be_read_answers_preview_unreadable()
    {
        byte[] truncated = [.. WordFixtures.Document([WordFixtures.Body("Hello")]).Take(30)];
        (HttpClient client, string projectId, string documentId) = await UploadedAsync("broken.docx", truncated);
        using HttpClient _ = client;

        JsonElement problem = await ProblemOfAsync(client, PreviewRoute(projectId, documentId), HttpStatusCode.UnprocessableEntity);

        problem.GetProperty("code").GetString().ShouldBe("Documents.PreviewUnreadable");
    }
}

using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Models.Documents;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Documents;

public sealed class OpenDocumentFileHandlerTests
{
    private const string WordType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string PowerPointType = "application/vnd.openxmlformats-officedocument.presentationml.presentation";

    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly OpenDocumentFileHandler _handler;

    public OpenDocumentFileHandlerTests() =>
        _handler = new OpenDocumentFileHandler(
            _documents, _fileStore, new DocumentContentInspector(new PackageLimits(20, 1_000, 1_000)));

    [Fact]
    public async Task A_pdf_is_served_as_a_pdf_under_its_own_name()
    {
        RequirementsDocument document = Stored("Payroll.pdf", "%PDF-1.7 body"u8.ToArray());

        Result<DocumentFile> result = await OpenAsync(document);

        result.Value.ContentType.ShouldBe("application/pdf");
        result.Value.FileName.ShouldBe("Payroll.pdf");
        result.Value.Content.Position.ShouldBe(0);
    }

    [Fact]
    public async Task A_word_file_is_served_with_the_word_type()
    {
        RequirementsDocument document = Stored("spec.docx", ZipFixtures.Package(ZipFixtures.WordMainContentType));

        Result<DocumentFile> result = await OpenAsync(document);

        result.Value.ContentType.ShouldBe(WordType);
    }

    [Fact]
    public async Task A_powerpoint_file_is_served_with_the_powerpoint_type()
    {
        RequirementsDocument document = Stored("deck.pptx", ZipFixtures.Package(ZipFixtures.PowerPointMainContentType));

        Result<DocumentFile> result = await OpenAsync(document);

        result.Value.ContentType.ShouldBe(PowerPointType);
    }

    [Fact]
    public async Task Html_saved_as_a_text_file_is_served_as_an_octet_stream_never_as_a_page()
    {
        RequirementsDocument document = Stored("notes.txt", "<html><script>alert(1)</script></html>"u8.ToArray());

        Result<DocumentFile> result = await OpenAsync(document);

        result.Value.ContentType.ShouldBe("application/octet-stream");
    }

    [Fact]
    public async Task An_old_office_file_is_served_as_an_octet_stream_so_it_can_still_be_saved()
    {
        RequirementsDocument document = Stored("old.doc", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0]);

        Result<DocumentFile> result = await OpenAsync(document);

        result.Value.ContentType.ShouldBe("application/octet-stream");
        result.Value.FileName.ShouldBe("old.doc");
    }

    [Fact]
    public async Task Pasted_text_is_named_with_a_txt_extension()
    {
        RequirementsDocument document = Stored("ignored", "Some text"u8.ToArray(), DocumentSource.Pasted);

        Result<DocumentFile> result = await OpenAsync(document);

        result.Value.FileName.ShouldBe("Pasted text.txt");
    }

    [Fact]
    public async Task A_document_still_queued_can_be_opened()
    {
        RequirementsDocument document = Stored("spec.md", "# Spec"u8.ToArray(), status: DocumentStatus.Queued);

        Result<DocumentFile> result = await OpenAsync(document);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task An_unknown_document_is_not_found()
    {
        Result<DocumentFile> result = await _handler.HandleAsync(
            new OpenDocumentFileQuery(_projectId.Value, DocumentId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
    }

    [Fact]
    public async Task A_document_of_another_project_is_not_found_and_its_file_is_not_opened()
    {
        RequirementsDocument document = Stored("spec.md", "x"u8.ToArray());

        Result<DocumentFile> result = await _handler.HandleAsync(
            new OpenDocumentFileQuery(ProjectId.New().Value, document.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
        _fileStore.DidNotReceiveWithAnyArgs().TryOpenRead(default);
    }

    [Fact]
    public async Task A_file_gone_from_disk_is_reported_as_missing()
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, DocumentStatus.Ready);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        _fileStore.TryOpenRead(document.Id).Returns((Stream?)null);

        Result<DocumentFile> result = await OpenAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.FileMissing);
    }

    private Task<Result<DocumentFile>> OpenAsync(RequirementsDocument document) =>
        _handler.HandleAsync(
            new OpenDocumentFileQuery(_projectId.Value, document.Id.Value), TestContext.Current.CancellationToken);

    private RequirementsDocument Stored(
        string fileName, byte[] bytes, DocumentSource source = DocumentSource.Uploaded, DocumentStatus status = DocumentStatus.Ready)
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, status, fileName, source: source);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        _fileStore.TryOpenRead(document.Id).Returns(new MemoryStream(bytes));
        return document;
    }
}

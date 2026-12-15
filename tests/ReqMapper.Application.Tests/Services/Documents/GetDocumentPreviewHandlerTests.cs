using System.Text;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Helpers.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Application.Services.Documents;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Documents;

public sealed class GetDocumentPreviewHandlerTests
{
    private const int MaxTextCharacters = 10;

    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly IWordPreviewReader _wordReader = Substitute.For<IWordPreviewReader>();
    private readonly ProjectId _projectId = ProjectId.New();
    private readonly GetDocumentPreviewHandler _handler;

    public GetDocumentPreviewHandlerTests() =>
        _handler = new GetDocumentPreviewHandler(
            _documents,
            _fileStore,
            new DocumentContentInspector(new PackageLimits(20, 1_000, 1_000)),
            _wordReader,
            new DocumentPreviewLimits(MaxWordBlocks: 50, MaxTextCharacters));

    [Fact]
    public async Task A_pdf_is_identified_and_carries_no_content()
    {
        RequirementsDocument document = Stored("Payroll.pdf", "%PDF-1.7 body"u8.ToArray());

        DocumentPreviewResponse preview = (await PreviewAsync(document)).Value;

        preview.Kind.ShouldBe("Pdf");
        preview.FileName.ShouldBe("Payroll.pdf");
        preview.DocumentId.ShouldBe(document.Id.Value);
        preview.Word.ShouldBeNull();
        preview.Text.ShouldBeNull();
    }

    [Fact]
    public async Task A_word_file_returns_the_blocks_the_reader_found()
    {
        RequirementsDocument document = Stored("spec.docx", ZipFixtures.Package(ZipFixtures.WordMainContentType));
        WordBlock heading = new(WordBlockKind.Heading, "Scope", 2, null, null, null);
        WordBlock table = new(WordBlockKind.Table, null, null, null, true, [["A", "B"], ["1", "2"]]);
        _wordReader.ReadAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new WordPreview([heading, table], IsTruncated: true)));

        DocumentPreviewResponse preview = (await PreviewAsync(document)).Value;

        preview.Kind.ShouldBe("Word");
        preview.Text.ShouldBeNull();
        preview.Word.ShouldNotBeNull().IsTruncated.ShouldBeTrue();
        preview.Word.Blocks.Count.ShouldBe(2);
        preview.Word.Blocks[0].ShouldBe(new WordBlockResponse("Heading", "Scope", 2, null, null, null));
        preview.Word.Blocks[1].Kind.ShouldBe("Table");
        preview.Word.Blocks[1].HasHeaderRow.ShouldBe(true);
        preview.Word.Blocks[1].Rows.ShouldNotBeNull().Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_word_file_the_reader_cannot_read_is_unreadable()
    {
        RequirementsDocument document = Stored("spec.docx", ZipFixtures.Package(ZipFixtures.WordMainContentType));
        _wordReader.ReadAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<WordPreview>(DocumentErrors.DamagedFile));

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.PreviewUnreadable);
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("README.md")]
    public async Task A_text_or_markdown_file_is_shown_as_its_source_text(string fileName)
    {
        RequirementsDocument document = Stored(fileName, "# Title *x*"u8.ToArray());

        DocumentPreviewResponse preview = (await PreviewAsync(document)).Value;

        preview.Kind.ShouldBe("Text");
        preview.Word.ShouldBeNull();
        preview.Text.ShouldNotBeNull().Text.ShouldBe("# Title *x*"[..MaxTextCharacters].ToString());
    }

    [Fact]
    public async Task Pasted_text_is_shown_as_text_under_its_display_name()
    {
        RequirementsDocument document = Stored("ignored", "Some text"u8.ToArray(), DocumentSource.Pasted);

        DocumentPreviewResponse preview = (await PreviewAsync(document)).Value;

        preview.Kind.ShouldBe("Text");
        preview.FileName.ShouldBe("Pasted text");
        preview.Text.ShouldNotBeNull().Text.ShouldBe("Some text");
        preview.Text.IsTruncated.ShouldBeFalse();
    }

    [Fact]
    public async Task Text_over_the_cap_is_cut_at_the_cap_and_flagged()
    {
        RequirementsDocument document = Stored("notes.txt", Encoding.UTF8.GetBytes(new string('a', MaxTextCharacters + 1)));

        TextPreviewResponse text = (await PreviewAsync(document)).Value.Text.ShouldNotBeNull();

        text.Text.Length.ShouldBe(MaxTextCharacters);
        text.IsTruncated.ShouldBeTrue();
    }

    [Fact]
    public async Task Text_cut_at_the_cap_does_not_split_a_surrogate_pair()
    {
        string source = new string('a', MaxTextCharacters - 1) + "\U0001F600";
        RequirementsDocument document = Stored("notes.txt", Encoding.UTF8.GetBytes(source));

        TextPreviewResponse text = (await PreviewAsync(document)).Value.Text.ShouldNotBeNull();

        text.Text.ShouldBe(new string('a', MaxTextCharacters - 1));
        text.IsTruncated.ShouldBeTrue();
    }

    [Fact]
    public async Task A_byte_order_mark_is_removed_from_the_text()
    {
        RequirementsDocument document = Stored("notes.txt", [.. Encoding.UTF8.GetPreamble(), .. "hi"u8.ToArray()]);

        TextPreviewResponse text = (await PreviewAsync(document)).Value.Text.ShouldNotBeNull();

        text.Text.ShouldBe("hi");
    }

    [Fact]
    public async Task A_powerpoint_file_is_not_supported()
    {
        RequirementsDocument document = Stored("deck.pptx", ZipFixtures.Package(ZipFixtures.PowerPointMainContentType));

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.PreviewNotSupported);
    }

    [Fact]
    public async Task An_old_office_file_is_not_supported()
    {
        RequirementsDocument document = Stored("old.doc", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0]);

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.PreviewNotSupported);
    }

    [Fact]
    public async Task Another_zip_package_is_not_supported()
    {
        RequirementsDocument document = Stored("sheet.xlsx", ZipFixtures.Package(ZipFixtures.SpreadsheetMainContentType));

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.PreviewNotSupported);
    }

    [Fact]
    public async Task A_binary_file_is_not_supported()
    {
        RequirementsDocument document = Stored("data.bin", [1, 2, 0, 3, 4]);

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.PreviewNotSupported);
    }

    [Fact]
    public async Task A_package_over_the_limits_is_unreadable()
    {
        RequirementsDocument document = Stored("big.docx", ZipFixtures.Package(ZipFixtures.WordMainContentType, extraEntries: 30));

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.PreviewUnreadable);
    }

    [Theory]
    [InlineData(DocumentStatus.Queued)]
    [InlineData(DocumentStatus.Extracting)]
    [InlineData(DocumentStatus.Failed)]
    public async Task A_document_that_is_not_ready_still_previews_from_its_file(DocumentStatus status)
    {
        RequirementsDocument document = Stored("Payroll.pdf", "%PDF-1.7 body"u8.ToArray(), status: status);

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Value.Kind.ShouldBe("Pdf");
    }

    [Fact]
    public async Task An_unknown_document_is_not_found()
    {
        Result<DocumentPreviewResponse> result = await _handler.HandleAsync(
            new GetDocumentPreviewQuery(_projectId.Value, DocumentId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
    }

    [Fact]
    public async Task A_document_of_another_project_is_not_found_and_its_file_is_not_opened()
    {
        RequirementsDocument document = Stored("spec.md", "x"u8.ToArray());

        Result<DocumentPreviewResponse> result = await _handler.HandleAsync(
            new GetDocumentPreviewQuery(ProjectId.New().Value, document.Id.Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.DocumentNotFound);
        _fileStore.DidNotReceiveWithAnyArgs().TryOpenRead(default);
    }

    [Fact]
    public async Task A_file_gone_from_disk_is_reported_as_missing()
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, DocumentStatus.Ready);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        _fileStore.TryOpenRead(document.Id).Returns((Stream?)null);

        Result<DocumentPreviewResponse> result = await PreviewAsync(document);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.FileMissing);
    }

    [Fact]
    public async Task The_stream_is_disposed_on_success_and_on_failure()
    {
        var textStream = new TrackingStream("hello"u8.ToArray());
        RequirementsDocument text = Stored("a.txt", textStream);
        var binaryStream = new TrackingStream([0, 1, 2]);
        RequirementsDocument binary = Stored("b.bin", binaryStream);

        await PreviewAsync(text);
        await PreviewAsync(binary);

        textStream.IsDisposed.ShouldBeTrue();
        binaryStream.IsDisposed.ShouldBeTrue();
    }

    private Task<Result<DocumentPreviewResponse>> PreviewAsync(RequirementsDocument document) =>
        _handler.HandleAsync(
            new GetDocumentPreviewQuery(_projectId.Value, document.Id.Value), TestContext.Current.CancellationToken);

    private RequirementsDocument Stored(
        string fileName, byte[] bytes, DocumentSource source = DocumentSource.Uploaded, DocumentStatus status = DocumentStatus.Ready) =>
        Stored(fileName, new MemoryStream(bytes), source, status);

    private RequirementsDocument Stored(
        string fileName, Stream content, DocumentSource source = DocumentSource.Uploaded, DocumentStatus status = DocumentStatus.Ready)
    {
        RequirementsDocument document = DocumentBuilder.In(_projectId, status, fileName, source: source);
        _documents.FindAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        _fileStore.TryOpenRead(document.Id).Returns(content);
        return document;
    }

    private sealed class TrackingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }
}

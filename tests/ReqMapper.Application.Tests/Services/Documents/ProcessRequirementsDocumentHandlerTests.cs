using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Helpers.Documents;
using ReqMapper.Application.Services.Documents;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Documents;

public sealed class ProcessRequirementsDocumentHandlerTests
{
    private const int MaxChunks = 2;
    private const int Budget = 100;

    private static readonly byte[] _markdownBytes = "# Billing\nInvoices are monthly."u8.ToArray();

    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly IDocumentChunkStore _chunks = Substitute.For<IDocumentChunkStore>();
    private readonly IIngestionProgressPublisher _publisher = Substitute.For<IIngestionProgressPublisher>();
    private readonly RecordingLogger<ProcessRequirementsDocumentHandler> _logger = new();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now);
    private readonly List<string> _events = [];
    private readonly RequirementsDocument _document;
    private byte[] _fileBytes = _markdownBytes;

    public ProcessRequirementsDocumentHandlerTests()
    {
        _document = DocumentBuilder.In(ProjectId.New(), DocumentStatus.Queued);
        _documents.FindAsync(_document.Id, Arg.Any<CancellationToken>()).Returns(_document);
        _documents.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _events.Add("save");
            return Task.CompletedTask;
        });
        _publisher.When(publisher => publisher.Publish(Arg.Any<DocumentProgress>()))
            .Do(call => _events.Add($"publish:{call.Arg<DocumentProgress>().Status}"));
        _fileStore.OpenRead(_document.Id).Returns(_ => new MemoryStream(_fileBytes));
    }

    [Fact]
    public async Task A_readable_document_goes_through_every_status_to_ready_with_its_chunk_count()
    {
        var extractor = new FakeDocumentTextExtractor([Ok(Heading("Billing", 1), Line(2, "Invoices are monthly."))]);

        Result result = await HandleAsync(extractor);

        result.IsSuccess.ShouldBeTrue();
        _document.Status.ShouldBe(DocumentStatus.Ready);
        _document.ChunkCount.ShouldBe(1);
        _document.Format.ShouldBe(DocumentFormat.Markdown);
        await _chunks.Received(1).AddRangeAsync(
            Arg.Is<IReadOnlyList<DocumentChunk>>(saved => saved.Count == 1 && saved[0].Index == 0 && saved[0].OwnerId == _document.OwnerId),
            TestContext.Current.CancellationToken);
        _publisher.Received().Publish(Arg.Is<DocumentProgress>(p => p.Status == DocumentStatus.Ready && p.ChunkCount == 1));
    }

    [Fact]
    public async Task Every_status_is_saved_before_it_is_published()
    {
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "Some text."))]);

        await HandleAsync(extractor);

        _events.ShouldBe(
        [
            "save", "publish:Checking",
            "save", "publish:Extracting",
            "save", "publish:Chunking",
            "save", "publish:Ready",
        ]);
    }

    [Fact]
    public async Task The_first_bytes_decide_the_signature_the_extractor_is_asked_about()
    {
        _fileBytes = "%PDF-1.7 pretending to be text"u8.ToArray();
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "Some text."))]);

        await HandleAsync(extractor);

        ExtractionCandidate candidate = extractor.LastCandidate.ShouldNotBeNull();
        candidate.Signature.ShouldBe(ContentSignature.Pdf);
        candidate.Extension.ShouldBe(".md");
        candidate.Source.ShouldBe(DocumentSource.Uploaded);
    }

    [Fact]
    public async Task Progress_is_published_only_when_the_whole_percent_changes()
    {
        var extractor = new FakeDocumentTextExtractor(
        [
            Ok(percent: 0, Line(1, "a")),
            Ok(percent: 40, Line(2, "b")),
            Ok(percent: 40, Line(3, "c")),
            Ok(percent: 80, Line(4, "d")),
        ]);

        await HandleAsync(extractor);

        _publisher.Received(1).Publish(Arg.Is<DocumentProgress>(p => p.Status == DocumentStatus.Extracting && p.Percent == 40));
        _publisher.Received(1).Publish(Arg.Is<DocumentProgress>(p => p.Status == DocumentStatus.Extracting && p.Percent == 80));
    }

    [Fact]
    public async Task More_chunks_than_the_limit_fails_the_document_deletes_the_chunks_and_stops_reading()
    {
        ExtractedPart[] parts = [.. Enumerable.Range(1, 6).Select(page => PageOf(page, new string('x', Budget - 10)))];
        var extractor = new FakeDocumentTextExtractor([.. parts.Select(Result.Success)]);

        Result result = await HandleAsync(extractor);

        result.IsSuccess.ShouldBeTrue();
        _document.Status.ShouldBe(DocumentStatus.Failed);
        _document.Failure.ShouldNotBeNull().Code.ShouldBe("Documents.TooManyChunks");
        extractor.ResultsPulled.ShouldBeLessThan(parts.Length);
        await _chunks.Received(2).DeleteForDocumentAsync(_document.Id, TestContext.Current.CancellationToken);
        _publisher.Received().Publish(Arg.Is<DocumentProgress>(p => p.Status == DocumentStatus.Failed));
    }

    [Fact]
    public async Task Exceeding_the_chunk_limit_writes_operator_detail_to_a_warning_log()
    {
        ExtractedPart[] parts = [.. Enumerable.Range(1, 6).Select(page => PageOf(page, new string('x', Budget - 10)))];
        var extractor = new FakeDocumentTextExtractor([.. parts.Select(Result.Success)]);

        await HandleAsync(extractor);

        RecordingLogger<ProcessRequirementsDocumentHandler>.LogEntry entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldContain(_document.Id.Value.ToString());
        entry.Message.ShouldContain(MaxChunks.ToString(System.Globalization.CultureInfo.InvariantCulture));
        entry.Message.ShouldContain("Ingestion:MaxChunksPerDocument");
    }

    [Fact]
    public async Task Exactly_the_chunk_limit_is_accepted()
    {
        var extractor = new FakeDocumentTextExtractor(
        [
            Result.Success(PageOf(1, new string('x', Budget - 10))),
            Result.Success(PageOf(2, new string('y', Budget - 10))),
        ]);

        await HandleAsync(extractor);

        _document.Status.ShouldBe(DocumentStatus.Ready);
        _document.ChunkCount.ShouldBe(MaxChunks);
        _logger.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_old_office_file_fails_the_document_before_extraction_starts()
    {
        _fileBytes = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0];
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "Some text."))]);

        Result result = await HandleAsync(extractor);

        result.IsSuccess.ShouldBeTrue();
        _document.Status.ShouldBe(DocumentStatus.Failed);
        _document.Failure.ShouldNotBeNull().Code.ShouldBe("Documents.LegacyOfficeFile");
        extractor.ResultsPulled.ShouldBe(0);
        _events.ShouldNotContain("publish:Extracting");
    }

    [Fact]
    public async Task A_zip_the_inspector_refuses_fails_the_document_straight_after_checking()
    {
        _fileBytes = ZipFixtures.WordPackageWithEndRecordCount(ushort.MaxValue);
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "Some text."))]);

        await HandleAsync(extractor);

        _document.Failure.ShouldNotBeNull().Code.ShouldBe("Documents.PackageLimitExceeded");
        _events.ShouldBe(["save", "publish:Checking", "save", "publish:Failed"]);
    }

    [Fact]
    public async Task The_signature_of_a_word_package_reaches_the_extractor()
    {
        _fileBytes = ZipFixtures.Package(ZipFixtures.WordMainContentType);
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "Some text."))]);

        await HandleAsync(extractor);

        extractor.LastCandidate.ShouldNotBeNull().Signature.ShouldBe(ContentSignature.WordDocument);
    }

    [Fact]
    public async Task A_file_no_extractor_accepts_fails_the_document_with_the_unsupported_type_reason()
    {
        var extractor = new FakeDocumentTextExtractor([], accepts: _ => false, acceptedExtensions: [".txt", ".md"]);

        Result result = await HandleAsync(extractor);

        result.IsSuccess.ShouldBeTrue();
        _document.Status.ShouldBe(DocumentStatus.Failed);
        _document.Failure.ShouldNotBeNull().Code.ShouldBe("Documents.UnsupportedType");
        extractor.ResultsPulled.ShouldBe(0);
        _events.ShouldBe(["save", "publish:Checking", "save", "publish:Failed"]);
    }

    [Fact]
    public async Task A_failed_extraction_result_fails_the_document_with_that_reason_and_deletes_the_chunks()
    {
        var extractor = new FakeDocumentTextExtractor(
        [
            Ok(Line(1, "Some text.")),
            Result.Failure<ExtractedPart>(DocumentErrors.NotUtf8Text),
        ]);

        Result result = await HandleAsync(extractor);

        result.IsSuccess.ShouldBeTrue();
        _document.Status.ShouldBe(DocumentStatus.Failed);
        _document.Failure.ShouldNotBeNull().Code.ShouldBe(DocumentErrors.NotUtf8Text.Code);
        await _chunks.Received(2).DeleteForDocumentAsync(_document.Id, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_document_without_text_fails_with_the_no_text_reason()
    {
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "   "), Line(2, ""))]);

        Result result = await HandleAsync(extractor);

        result.IsSuccess.ShouldBeTrue();
        _document.Status.ShouldBe(DocumentStatus.Failed);
        _document.Failure.ShouldNotBeNull().Code.ShouldBe(DocumentErrors.NoText.Code);
    }

    [Fact]
    public async Task A_document_whose_row_is_gone_is_skipped()
    {
        var gone = new ProcessRequirementsDocumentCommand(DocumentId.New());
        var extractor = new FakeDocumentTextExtractor([]);

        Result result = await CreateHandler(extractor).HandleAsync(gone, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _events.ShouldBeEmpty();
        _fileStore.DidNotReceiveWithAnyArgs().OpenRead(default);
    }

    [Fact]
    public async Task A_document_that_is_not_queued_is_a_conflict_and_nothing_is_published()
    {
        RequirementsDocument running = DocumentBuilder.In(ProjectId.New(), DocumentStatus.Extracting);
        _documents.FindAsync(running.Id, Arg.Any<CancellationToken>()).Returns(running);
        var extractor = new FakeDocumentTextExtractor([]);

        Result result = await CreateHandler(extractor).HandleAsync(
            new ProcessRequirementsDocumentCommand(running.Id), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        running.Status.ShouldBe(DocumentStatus.Extracting);
        _events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Cancellation_propagates_and_leaves_the_status_for_restart_recovery()
    {
        var extractor = new FakeDocumentTextExtractor([Ok(Line(1, "Some text."))], throwAfterResults: new OperationCanceledException());

        await Should.ThrowAsync<OperationCanceledException>(() => HandleAsync(extractor));

        _document.Status.ShouldBe(DocumentStatus.Extracting);
        _events.ShouldNotContain("publish:Failed");
    }

    [Fact]
    public async Task Chunks_are_saved_in_batches_before_the_document_is_complete()
    {
        const int PageTotal = 120;
        var largeLimit = CreateHandler(
            new FakeDocumentTextExtractor(
            [
                .. Enumerable.Range(1, PageTotal).Select(page => Result.Success(PageOf(page, new string('x', Budget - 10)))),
            ]),
            maxChunks: 1_000);

        Result result = await largeLimit.HandleAsync(
            new ProcessRequirementsDocumentCommand(_document.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _document.ChunkCount.ShouldBe(PageTotal);
        await _chunks.Received(3).AddRangeAsync(Arg.Any<IReadOnlyList<DocumentChunk>>(), TestContext.Current.CancellationToken);
    }

    private Task<Result> HandleAsync(FakeDocumentTextExtractor extractor) =>
        CreateHandler(extractor).HandleAsync(
            new ProcessRequirementsDocumentCommand(_document.Id), TestContext.Current.CancellationToken);

    private ProcessRequirementsDocumentHandler CreateHandler(FakeDocumentTextExtractor extractor, int maxChunks = MaxChunks) =>
        new(
            _documents,
            _fileStore,
            _chunks,
            _publisher,
            new DocumentContentInspector(new PackageLimits(100, 1_000_000, 1_000_000)),
            new DocumentExtractorSelector([extractor]),
            new ChunkingSettings(Budget, 20),
            new IngestionPolicy(1_000_000, maxChunks, 3),
            _time,
            _logger);

    private static Result<ExtractedPart> Ok(params ExtractedLine[] lines) => Ok(null, lines);

    private static Result<ExtractedPart> Ok(int? percent, params ExtractedLine[] lines) =>
        Result.Success(new ExtractedPart(lines, null, null, percent));

    private static ExtractedPart PageOf(int page, string text) => new([Line(page, text)], page, null, null);

    private static ExtractedLine Line(int number, string text) => new(number, text, null);

    private static ExtractedLine Heading(string title, int level) => new(1, title, level);
}

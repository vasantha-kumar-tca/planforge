using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Documents;

public sealed class ProcessRequirementsDocumentTracingTests : IDisposable
{
    private const string SourceName = "PlanForge.Ingestion";
    private const string SecretLine = "The secret sentence of the document.";

    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly RequirementsDocument _document;
    private readonly ActivitySource _testSource = new("PlanForge.Application.Tests.Ingestion");
    private readonly ActivityListener _listener;
    private readonly List<Activity> _spans = [];

    public ProcessRequirementsDocumentTracingTests()
    {
        _document = DocumentBuilder.In(ProjectId.New(), DocumentStatus.Queued);
        _documents.FindAsync(_document.Id, Arg.Any<CancellationToken>()).Returns(_document);
        _fileStore.OpenRead(_document.Id).Returns(_ => new MemoryStream("# Billing"u8.ToArray()));
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is SourceName or "PlanForge.Application.Tests.Ingestion",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                lock (_spans)
                {
                    _spans.Add(span);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    [Fact]
    public async Task The_three_stages_are_traced_in_order_under_the_caller()
    {
        using Activity parent = StartParent();

        await HandleAsync(new FakeDocumentTextExtractor([PageOf(1, SecretLine)]));

        OwnSpans(parent).Select(span => span.OperationName).ShouldBe(
            ["planforge.ingestion.checking", "planforge.ingestion.extracting", "planforge.ingestion.chunking"]);
    }

    [Fact]
    public async Task The_extracting_span_counts_the_pages_read_and_the_chunking_span_the_chunks_made()
    {
        using Activity parent = StartParent();

        await HandleAsync(new FakeDocumentTextExtractor([PageOf(1, "One."), PageOf(2, "Two."), PageOf(3, "Three.")]));

        Activity extracting = Span(parent, "planforge.ingestion.extracting");
        extracting.GetTagItem("planforge.document.pages_read").ShouldBe(3);
        Span(parent, "planforge.ingestion.chunking").GetTagItem("planforge.document.chunk_count").ShouldBe(1);
    }

    [Fact]
    public async Task The_checking_span_carries_the_document_format()
    {
        using Activity parent = StartParent();

        await HandleAsync(new FakeDocumentTextExtractor([PageOf(1, "One.")]));

        Span(parent, "planforge.ingestion.checking").GetTagItem("planforge.document.format").ShouldBe("Markdown");
    }

    [Fact]
    public async Task Each_new_percent_is_a_progress_event_with_the_percent_and_the_page()
    {
        using Activity parent = StartParent();
        var parts = new[]
        {
            Result.Success(new ExtractedPart([Line("One.")], 1, null, 40)),
            Result.Success(new ExtractedPart([Line("Two.")], 2, null, 80)),
        };

        await HandleAsync(new FakeDocumentTextExtractor(parts));

        var progress = Span(parent, "planforge.ingestion.extracting").Events.Where(e => e.Name == "progress").ToList();
        progress.Count.ShouldBeGreaterThanOrEqualTo(2);
        progress[0].Tags.ShouldContain(tag => tag.Key == "percent" && Equals(tag.Value, 40));
        progress[0].Tags.ShouldContain(tag => tag.Key == "page" && Equals(tag.Value, 1));
    }

    [Fact]
    public async Task A_document_the_checker_refuses_ends_the_checking_span_with_the_error_code_only()
    {
        using Activity parent = StartParent();
        var extractor = new FakeDocumentTextExtractor([], accepts: _ => false);

        await HandleAsync(extractor);

        Activity checking = Span(parent, "planforge.ingestion.checking");
        checking.Status.ShouldBe(ActivityStatusCode.Error);
        checking.StatusDescription.ShouldBe("Documents.UnsupportedType");
    }

    [Fact]
    public async Task No_span_tag_or_event_holds_a_line_of_the_document()
    {
        using Activity parent = StartParent();

        await HandleAsync(new FakeDocumentTextExtractor([PageOf(1, SecretLine)]));

        foreach (Activity span in OwnSpans(parent))
        {
            span.TagObjects.Select(tag => tag.Value?.ToString()).ShouldNotContain(value => value != null && value.Contains("secret"));
            span.Events.SelectMany(e => e.Tags).Select(tag => tag.Value?.ToString())
                .ShouldNotContain(value => value != null && value.Contains("secret"));
        }
    }

    [Fact]
    public async Task Without_a_listener_the_document_is_still_processed()
    {
        _listener.Dispose();

        await HandleAsync(new FakeDocumentTextExtractor([PageOf(1, "One.")]));

        _document.Status.ShouldBe(DocumentStatus.Ready);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _testSource.Dispose();
    }

    private Activity StartParent() =>
        _testSource.StartActivity("test.parent") ?? throw new InvalidOperationException("The test listener did not sample the parent span.");

    private List<Activity> OwnSpans(Activity parent)
    {
        lock (_spans)
        {
            return _spans.Where(span => span.TraceId == parent.TraceId && span.Source.Name == SourceName).ToList();
        }
    }

    private Activity Span(Activity parent, string name) => OwnSpans(parent).Single(span => span.OperationName == name);

    private Task<Result> HandleAsync(FakeDocumentTextExtractor extractor)
    {
        var handler = new ProcessRequirementsDocumentHandler(
            _documents,
            _fileStore,
            Substitute.For<IDocumentChunkStore>(),
            Substitute.For<IIngestionProgressPublisher>(),
            new DocumentContentInspector(new PackageLimits(100, 1_000_000, 1_000_000)),
            new DocumentExtractorSelector([extractor]),
            new ChunkingSettings(100, 20),
            new IngestionPolicy(1_000_000, 50, 3),
            new FakeTimeProvider(ProjectBuilder.Now),
            new RecordingLogger<ProcessRequirementsDocumentHandler>());

        return handler.HandleAsync(new ProcessRequirementsDocumentCommand(_document.Id), TestContext.Current.CancellationToken);
    }

    private static Result<ExtractedPart> PageOf(int page, string text) =>
        Result.Success(new ExtractedPart([Line(text)], page, null, null));

    private static ExtractedLine Line(string text) => new(1, text, null);
}

using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Models.Documents;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Documents;

public sealed class UploadRequirementsDocumentHandlerTests
{
    private const long MaxFileBytes = 100;

    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IRequirementsDocumentRepository _documents = Substitute.For<IRequirementsDocumentRepository>();
    private readonly IDocumentFileStore _fileStore = Substitute.For<IDocumentFileStore>();
    private readonly RecordingJobScheduler _scheduler;
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeTimeProvider _time = new(ProjectBuilder.Now);
    private readonly Project _project = ProjectBuilder.Valid();
    private readonly List<string> _events = [];
    private readonly UploadRequirementsDocumentHandler _handler;

    public UploadRequirementsDocumentHandlerTests()
    {
        _currentUser.Id.Returns(ProjectBuilder.Owner);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _fileStore
            .WriteAsync(Arg.Any<DocumentId>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(call => CountBytesAsync(call.Arg<Stream>()));

        _documents.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _events.Add("save");
            return Task.CompletedTask;
        });
        _scheduler = new RecordingJobScheduler(() => _events.Add("schedule"));

        _handler = new UploadRequirementsDocumentHandler(
            _projects,
            _documents,
            _fileStore,
            _scheduler,
            _currentUser,
            new IngestionPolicy(MaxFileBytes, 500, 3),
            _time);
    }

    [Fact]
    public async Task An_uploaded_file_is_stored_saved_as_queued_and_scheduled()
    {
        Result<DocumentResponse> result = await UploadAsync("spec.md", 20);

        DocumentResponse response = result.Value;
        response.Status.ShouldBe("Queued");
        response.FileName.ShouldBe("spec.md");
        response.Source.ShouldBe("Uploaded");
        response.SizeBytes.ShouldBe(20);
        response.ProjectId.ShouldBe(_project.Id.Value);
        await _documents.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
        _scheduler.Jobs.ShouldHaveSingleItem().ShouldBe(new IngestionJob(new DocumentId(response.Id), ProjectBuilder.Owner));
        await _fileStore.DidNotReceiveWithAnyArgs().DeleteAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_row_is_saved_before_the_job_is_scheduled()
    {
        await UploadAsync("spec.md", 20);

        _events.ShouldBe(["save", "schedule"]);
    }

    [Fact]
    public async Task A_file_of_exactly_the_limit_is_accepted()
    {
        Result<DocumentResponse> result = await UploadAsync("spec.md", (int)MaxFileBytes);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Text_without_a_file_name_is_pasted_text()
    {
        Result<DocumentResponse> result = await UploadAsync(null, 20);

        result.Value.Source.ShouldBe("Pasted");
        result.Value.FileName.ShouldBe(DisplayFileName.PastedValue);
    }

    [Fact]
    public async Task A_declared_length_over_the_limit_is_refused_before_anything_is_written()
    {
        Result<DocumentResponse> result = await UploadAsync("spec.md", 20, declaredLength: MaxFileBytes + 1);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.TooLarge);
        await _fileStore.DidNotReceiveWithAnyArgs().WriteAsync(default, Stream.Null, TestContext.Current.CancellationToken);
        _documents.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task A_stream_over_the_limit_is_refused_and_leaves_no_row_and_no_file()
    {
        Result<DocumentResponse> result = await UploadAsync("spec.md", (int)MaxFileBytes + 50);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.TooLarge);
        _documents.DidNotReceiveWithAnyArgs().Add(default!);
        await _documents.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _fileStore.Received(1).DeleteAsync(Arg.Any<DocumentId>(), CancellationToken.None);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_empty_upload_is_refused_and_leaves_no_row_and_no_file()
    {
        Result<DocumentResponse> result = await UploadAsync("spec.md", 0);

        result.Errors.ShouldHaveSingleItem().ShouldBe(DocumentErrors.Empty);
        _documents.DidNotReceiveWithAnyArgs().Add(default!);
        await _fileStore.Received(1).DeleteAsync(Arg.Any<DocumentId>(), CancellationToken.None);
    }

    [Fact]
    public async Task An_unknown_project_is_not_found_and_nothing_is_written()
    {
        var command = new UploadRequirementsDocumentCommand(
            ProjectId.New().Value, "spec.md", new MemoryStream(new byte[20]), null);

        Result<DocumentResponse> result = await _handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ProjectErrors.ProjectNotFound);
        await _fileStore.DidNotReceiveWithAnyArgs().WriteAsync(default, Stream.Null, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_stored_file_is_deleted_when_saving_the_row_fails()
    {
        _documents.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("db down")));

        await Should.ThrowAsync<InvalidOperationException>(() => UploadAsync("spec.md", 20));

        await _fileStore.Received(1).DeleteAsync(Arg.Any<DocumentId>(), CancellationToken.None);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    private Task<Result<DocumentResponse>> UploadAsync(string? fileName, int bytes, long? declaredLength = null)
    {
        var command = new UploadRequirementsDocumentCommand(
            _project.Id.Value, fileName, new MemoryStream(new byte[bytes]), declaredLength);

        return _handler.HandleAsync(command, TestContext.Current.CancellationToken);
    }

    private static async Task<long> CountBytesAsync(Stream content)
    {
        using var sink = new MemoryStream();
        await content.CopyToAsync(sink);
        return sink.Length;
    }
}

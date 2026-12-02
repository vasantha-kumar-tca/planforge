using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class IngestionRecoveryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private const int MaxProcessingAttempts = 3;

    private readonly UserId _alice = TestOwners.Fresh();
    private readonly UserId _bob = TestOwners.Fresh();

    [Fact]
    public async Task Unfinished_documents_of_every_owner_are_queued_again_for_their_own_owner()
    {
        await using IngestionTestHost host = NewHost();
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument aliceDocument = await host.AddDocumentAsync(_alice, "a.md", "# A", ct);
        RequirementsDocument bobDocument = await host.AddDocumentAsync(_bob, "b.md", "# B", ct);
        await StartExtractingAsync(aliceDocument, ct);

        await host.CreateRecoveryService().StartAsync(ct);

        IReadOnlyList<IngestionJob> queued = DrainQueue(host);
        queued.ShouldContain(new IngestionJob(aliceDocument.Id, _alice));
        queued.ShouldContain(new IngestionJob(bobDocument.Id, _bob));
        (await host.LoadAsync(_alice, aliceDocument.Id, ct)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Queued);
    }

    [Fact]
    public async Task A_document_that_started_too_often_is_failed_instead_of_queued()
    {
        await using IngestionTestHost host = NewHost();
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await host.AddDocumentAsync(_alice, "spec.md", "# A", ct);
        await StartExtractingAsync(document, ct, attempts: MaxProcessingAttempts);

        await host.CreateRecoveryService().StartAsync(ct);

        DrainQueue(host).ShouldNotContain(job => job.DocumentId == document.Id);
        RequirementsDocument stored = (await host.LoadAsync(_alice, document.Id, ct)).ShouldNotBeNull();
        stored.Status.ShouldBe(DocumentStatus.Failed);
        stored.Failure.ShouldNotBeNull().Code.ShouldBe(DocumentErrors.ProcessingInterrupted(MaxProcessingAttempts).Code);
    }

    [Fact]
    public async Task Finished_documents_are_left_alone()
    {
        await using IngestionTestHost host = NewHost();
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await host.SaveDocumentAsync(_alice, "spec.md", ct);
        await FailAsync(document, ct);

        await host.CreateRecoveryService().StartAsync(ct);

        DrainQueue(host).ShouldNotContain(job => job.DocumentId == document.Id);
        (await host.LoadAsync(_alice, document.Id, ct)).ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Failed);
    }

    [Fact]
    public async Task A_stored_file_that_belongs_to_no_document_is_deleted_and_the_files_of_documents_stay()
    {
        await using IngestionTestHost host = NewHost();
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await host.AddDocumentAsync(_alice, "spec.md", "# A", ct);
        var orphan = DocumentId.New();
        await host.StoreFileAsync(orphan, "left behind by a crashed upload", ct);

        await host.CreateRecoveryService().StartAsync(ct);

        host.Files.ListStoredDocumentIds().ShouldBe([document.Id]);
    }

    private IngestionTestHost NewHost() => new(database.ConnectionString, database.CreateContext);

    private static List<IngestionJob> DrainQueue(IngestionTestHost host)
    {
        List<IngestionJob> queued = [];
        while (host.Scheduler.Reader.TryRead(out IngestionJob? job))
        {
            queued.Add(job);
        }

        return queued;
    }

    // Each earlier attempt is a start that a restart interrupted: Checking, then back to Queued.
    private async Task StartExtractingAsync(RequirementsDocument document, CancellationToken ct, int attempts = 1)
    {
        for (int earlier = 1; earlier < attempts; earlier++)
        {
            document.BeginChecking(_now);
            document.RecoverAfterRestart(int.MaxValue, _now);
        }

        document.BeginChecking(_now);
        document.BeginExtracting(Domain.Documents.DocumentFormat.Markdown, _now);
        await UpdateAsync(document, ct);
    }

    private async Task FailAsync(RequirementsDocument document, CancellationToken ct)
    {
        document.Fail(DocumentErrors.ProcessingError, _now);
        await UpdateAsync(document, ct);
    }

    private async Task UpdateAsync(RequirementsDocument document, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(document.OwnerId);
        context.RequirementsDocuments.Update(document);
        await context.SaveChangesAsync(ct);
    }
}

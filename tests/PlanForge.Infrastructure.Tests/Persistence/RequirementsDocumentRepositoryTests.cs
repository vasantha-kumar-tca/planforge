using Microsoft.EntityFrameworkCore;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

public sealed class RequirementsDocumentRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly DateTimeOffset _start = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_failed_document_is_read_back_with_its_failure()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await SaveProject(ct);
        RequirementsDocument document = IngestionData.Document(_owner, project.Id, "spec.md");
        document.Fail(DocumentErrors.ProcessingError, _start);
        await Save(document, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        RequirementsDocument loaded = (await new RequirementsDocumentRepository(context).FindAsync(document.Id, ct)).ShouldNotBeNull();

        loaded.DisplayFileName.Value.ShouldBe("spec.md");
        loaded.Source.ShouldBe(DocumentSource.Uploaded);
        loaded.Status.ShouldBe(DocumentStatus.Failed);
        loaded.Failure.ShouldBe(new DocumentFailure(DocumentErrors.ProcessingError.Code, DocumentErrors.ProcessingError.Message));
        loaded.ProjectId.ShouldBe(project.Id);
        loaded.SizeBytes.ShouldBe(1_024);
    }

    [Fact]
    public async Task A_new_document_reads_back_without_failure_format_or_chunk_count()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await SaveProject(ct);
        RequirementsDocument document = IngestionData.Document(_owner, project.Id);
        await Save(document, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        RequirementsDocument loaded = (await new RequirementsDocumentRepository(context).FindAsync(document.Id, ct)).ShouldNotBeNull();

        loaded.Failure.ShouldBeNull();
        loaded.Format.ShouldBeNull();
        loaded.ChunkCount.ShouldBeNull();
    }

    [Fact]
    public async Task A_status_change_is_saved()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await SaveProject(ct);
        RequirementsDocument document = IngestionData.Document(_owner, project.Id);
        await Save(document, ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new RequirementsDocumentRepository(context);
            RequirementsDocument tracked = (await repository.FindAsync(document.Id, ct)).ShouldNotBeNull();
            tracked.BeginChecking(_start);
            tracked.BeginExtracting(Domain.Documents.DocumentFormat.Markdown, _start);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        RequirementsDocument loaded = (await new RequirementsDocumentRepository(reading).FindAsync(document.Id, ct)).ShouldNotBeNull();
        loaded.Status.ShouldBe(DocumentStatus.Extracting);
        loaded.Format.ShouldBe(Domain.Documents.DocumentFormat.Markdown);
        loaded.ProcessingAttempts.ShouldBe(1);
    }

    [Fact]
    public async Task List_for_project_returns_its_documents_oldest_first_and_not_other_projects()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await SaveProject(ct);
        Project other = await SaveProject(ct);
        await Save(IngestionData.Document(_owner, project.Id, "newest.md", _start.AddHours(2)), ct);
        await Save(IngestionData.Document(_owner, project.Id, "oldest.md", _start), ct);
        await Save(IngestionData.Document(_owner, project.Id, "middle.md", _start.AddHours(1)), ct);
        await Save(IngestionData.Document(_owner, other.Id, "elsewhere.md"), ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        IReadOnlyList<RequirementsDocument> documents = await new RequirementsDocumentRepository(context).ListForProjectAsync(project.Id, ct);

        documents.Select(document => document.DisplayFileName.Value).ToList().ShouldBe(["oldest.md", "middle.md", "newest.md"]);
        context.ChangeTracker.Entries().ShouldBeEmpty();
    }

    [Fact]
    public async Task Find_and_list_do_not_show_another_owners_documents()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await SaveProject(ct);
        RequirementsDocument document = IngestionData.Document(_owner, project.Id);
        await Save(document, ct);

        await using PlanForgeDbContext strangerContext = database.CreateContext(TestOwners.Fresh());
        var repository = new RequirementsDocumentRepository(strangerContext);

        (await repository.FindAsync(document.Id, ct)).ShouldBeNull();
        (await repository.ListForProjectAsync(project.Id, ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Removing_a_document_removes_its_chunks()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await SaveProject(ct);
        RequirementsDocument document = IngestionData.Document(_owner, project.Id);
        await Save(document, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            context.DocumentChunks.Add(IngestionData.Chunk(_owner, document.Id, 0));
            await context.SaveChangesAsync(ct);
        }

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new RequirementsDocumentRepository(context);
            repository.Remove((await repository.FindAsync(document.Id, ct)).ShouldNotBeNull());
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        (await reading.RequirementsDocuments.CountAsync(ct)).ShouldBe(0);
        (await reading.DocumentChunks.CountAsync(ct)).ShouldBe(0);
    }

    private async Task<Project> SaveProject(CancellationToken ct)
    {
        Project project = IngestionData.Project(_owner);
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        context.Projects.Add(project);
        await context.SaveChangesAsync(ct);
        return project;
    }

    private async Task Save(RequirementsDocument document, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = new RequirementsDocumentRepository(context);
        repository.Add(document);
        await repository.SaveChangesAsync(ct);
    }
}

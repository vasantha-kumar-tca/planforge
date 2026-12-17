using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Tests.TestData;

using DomainReason = PlanForge.Domain.Planning.ClarificationReason;
using DomainRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Infrastructure.Tests.Persistence;

public sealed class PlanningRunRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_run_is_read_back_with_its_snapshot_progress_and_failure()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id, DocumentId.New(), DocumentId.New());
        run.RecordProgress(PlanningRunStage.Analysing, 2, 8, PlanningData.Now);
        run.Fail("Unexpected", "Planning stopped.", PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.ProjectId.ShouldBe(project.Id);
        loaded.DocumentIds.ShouldBe(run.DocumentIds);
        loaded.Status.ShouldBe(PlanningRunStatus.Failed);
        loaded.ChunksAnalysed.ShouldBe(2);
        loaded.ChunkTotal.ShouldBe(8);
        loaded.MapParallelism.ShouldBe(run.MapParallelism);
        loaded.TopologyVersion.ShouldBe(run.TopologyVersion);
        loaded.Failure.ShouldBe(new PlanningFailure("Unexpected", "Planning stopped."));
    }

    [Fact]
    public async Task A_run_without_failure_reads_back_without_one()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Failure.ShouldBeNull();
        loaded.Status.ShouldBe(PlanningRunStatus.Running);
    }

    [Fact]
    public async Task Reloading_a_run_forgets_unsaved_changes_and_lets_the_stored_run_fail()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = new PlanningRunRepository(context, new FakeTimeProvider());
            PlanningRun changed = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
            changed.AwaitBlueprintReview(PlanningData.Now).IsSuccess.ShouldBeTrue();

            PlanningRun reloaded = (await repository.ReloadAsync(run.Id, ct)).ShouldNotBeNull();

            reloaded.Status.ShouldBe(PlanningRunStatus.Running);
            reloaded.Fail("Unexpected", "Planning stopped.", PlanningData.Now).IsSuccess.ShouldBeTrue();
            await repository.SaveChangesAsync(ct);
        }

        (await FindAsync(run.Id, _owner, ct)).Status.ShouldBe(PlanningRunStatus.Failed);
    }

    [Fact]
    public async Task Warnings_are_read_back_in_the_order_they_were_recorded()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        run.RecordWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable, PlanningData.Now);
        run.RecordWarning(PlanningRunStage.ReviewingRisks, PlanningWarningCode.ExternalToolsUnavailable, PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Warnings.ShouldBe(
        [
            new PlanningRunWarning(PlanningRunStage.DesigningBlueprint, PlanningWarningCode.ExternalToolsUnavailable),
            new PlanningRunWarning(PlanningRunStage.ReviewingRisks, PlanningWarningCode.ExternalToolsUnavailable),
        ]);
    }

    [Fact]
    public async Task A_run_row_from_before_the_warnings_column_existed_reads_back_with_no_warnings()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            await context.Database.ExecuteSqlAsync($"""UPDATE "PlanningRuns" SET "Warnings" = NULL WHERE "Id" = {run.Id.Value}""", ct);
        }

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_clarification_is_read_back_with_its_summary_and_questions_in_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        run.RequestClarification(PlanningClarification.Create(DomainReason.NotBuildable, "A novel on heartbreak.", ["What should the system do?", "Who uses it?"]).Value, PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Status.ShouldBe(PlanningRunStatus.NeedsClarification);
        PlanningClarification clarification = loaded.Clarification.ShouldNotBeNull();
        clarification.Summary.ShouldBe("A novel on heartbreak.");
        clarification.Questions.ShouldBe(["What should the system do?", "Who uses it?"]);
    }

    [Theory]
    [InlineData(DomainReason.NotBuildable)]
    [InlineData(DomainReason.DifferentProducts)]
    [InlineData(DomainReason.ConflictingDocuments)]
    public async Task The_reason_of_a_clarification_is_read_back(DomainReason reason)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        run.RequestClarification(PlanningClarification.Create(reason, "Two products.", ["Which one?", "Can one move?"]).Value, PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Clarification.ShouldNotBeNull().Reason.ShouldBe(reason);
    }

    [Fact]
    public async Task A_clarification_saved_before_reasons_existed_reads_as_not_buildable()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        run.RequestClarification(PlanningClarification.Create(DomainReason.DifferentProducts, "Old.", ["Q1?", "Q2?"]).Value, PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            const string OldJson = """{"Summary":"Old.","Questions":["Q1?","Q2?"]}""";
            await context.Database.ExecuteSqlAsync($"""UPDATE "PlanningRuns" SET "Clarification" = {OldJson}::jsonb WHERE "Id" = {run.Id.Value}""", ct);
        }

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        PlanningClarification clarification = loaded.Clarification.ShouldNotBeNull();
        clarification.Reason.ShouldBe(DomainReason.NotBuildable);
        clarification.Summary.ShouldBe("Old.");
    }

    [Fact]
    public async Task A_run_without_a_clarification_and_a_row_from_before_the_column_read_back_without_one()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            await context.Database.ExecuteSqlAsync($"""UPDATE "PlanningRuns" SET "Clarification" = NULL WHERE "Id" = {run.Id.Value}""", ct);
        }

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Clarification.ShouldBeNull();
    }

    [Fact]
    public async Task A_project_can_start_a_new_run_after_a_run_needed_clarification()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun ended = PlanningData.Run(_owner, project.Id);
        ended.RequestClarification(PlanningClarification.Create(DomainReason.NotBuildable, "A poem.", ["What should it do?", "Who uses it?"]).Value, PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, ended, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);

        (await Repository(context).HasRunningRunAsync(project.Id, ct)).ShouldBeFalse();
        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);
    }

    [Fact]
    public async Task Another_owner_cannot_find_the_run()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        await using PlanForgeDbContext context = database.CreateContext(TestOwners.Fresh());
        var repository = Repository(context);

        (await repository.FindAsync(run.Id, ct)).ShouldBeNull();
        (await repository.HasRunningRunAsync(project.Id, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Has_running_run_is_true_only_while_the_run_is_running()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);

        (await repository.HasRunningRunAsync(project.Id, ct)).ShouldBeTrue();

        PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
        tracked.CompletePlan(PlanningData.Now);
        await repository.SaveChangesAsync(ct);
        (await repository.HasRunningRunAsync(project.Id, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_project_cannot_have_two_running_runs()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        repository.Add(PlanningData.Run(_owner, project.Id));

        DbUpdateException exception = await Should.ThrowAsync<DbUpdateException>(() => repository.SaveChangesAsync(ct));
        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Saving_a_second_running_run_reports_the_lost_race_instead_of_throwing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        repository.Add(PlanningData.Run(_owner, project.Id));

        (await repository.TrySaveChangesAsync(ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Saving_a_first_running_run_succeeds()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        repository.Add(PlanningData.Run(_owner, project.Id));

        (await repository.TrySaveChangesAsync(ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_project_can_start_a_new_run_after_the_last_one_finished()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun finished = PlanningData.Run(_owner, project.Id);
        finished.CompletePlan(PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, finished, ct);

        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        (await reading.PlanningRuns.CountAsync(run => run.ProjectId == project.Id, ct)).ShouldBe(2);
    }

    [Fact]
    public async Task A_digest_is_saved_with_the_run_and_read_back_whole()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
            tracked.CompletePlan(PlanningData.Now);
            repository.AddDigest(run.Id, PlanningData.Digest);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        RequirementsDigest digest = (await Repository(reading).FindDigestAsync(run.Id, ct)).ShouldNotBeNull();
        digest.ChunksAnalysed.ShouldBe(5);
        digest.Capabilities.ShouldHaveSingleItem().EvidenceIds.ShouldBe([new EvidenceId(1)]);
        digest.Technologies.ShouldHaveSingleItem().Stance.ShouldBe(TechnologyStance.Mandated);
        digest.Evidence.ShouldHaveSingleItem().Location.PageNumber.ShouldBe(2);
    }

    [Fact]
    public async Task A_run_without_a_digest_has_none_and_another_owner_cannot_read_a_digest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            repository.AddDigest(run.Id, PlanningData.Digest);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext stranger = database.CreateContext(TestOwners.Fresh());
        await using PlanForgeDbContext owner = database.CreateContext(_owner);

        (await Repository(stranger).FindDigestAsync(run.Id, ct)).ShouldBeNull();
        (await Repository(owner).FindDigestAsync(DomainRunId.New(), ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Saving_a_finished_run_stores_it_and_deletes_the_checkpoints_of_that_run_only()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        PlanningRun other = PlanningData.Run(_owner, (await PlanningData.SaveProjectAsync(database, _owner, ct)).Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await PlanningData.SaveAsync(database, _owner, other, ct);
        await SaveCheckpointAsync(run.Id, ct);
        await SaveCheckpointAsync(other.Id, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);

        (await repository.HasCheckpointAsync(run.Id, ct)).ShouldBeTrue();
        PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
        tracked.CompletePlan(PlanningData.Now);
        repository.AddDigest(run.Id, PlanningData.Digest);
        await repository.SaveFinishedRunAsync(run.Id, ct);

        (await repository.HasCheckpointAsync(run.Id, ct)).ShouldBeFalse();
        (await repository.HasCheckpointAsync(other.Id, ct)).ShouldBeTrue();
        (await FindAsync(run.Id, _owner, ct)).Status.ShouldBe(PlanningRunStatus.PlanReady);
        (await repository.FindDigestAsync(run.Id, ct)).ShouldNotBeNull();
    }

    [Fact]
    public async Task A_finished_run_whose_plan_number_is_taken_is_not_saved_and_can_be_finished_again()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await SaveCheckpointAsync(run.Id, ct);
        await using (PlanForgeDbContext other = database.CreateContext(_owner))
        {
            new PlanVersionRepository(other).Add(PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now), PlanContent.From(PlanningData.Proposal), null);
            await other.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        var plans = new PlanVersionRepository(context);
        PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
        tracked.CompletePlan(PlanningData.Now);
        plans.Add(PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now), PlanContent.From(PlanningData.Proposal), null);

        (await repository.SaveFinishedRunAsync(run.Id, ct)).ShouldBeFalse();

        PlanningRun reloaded = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
        reloaded.Status.ShouldBe(PlanningRunStatus.Running);
        (await repository.HasCheckpointAsync(run.Id, ct)).ShouldBeTrue();
        reloaded.CompletePlan(PlanningData.Now);
        plans.Add(PlanVersion.CreateFirst(_owner, project.Id, run.Id, await plans.NextNumberAsync(project.Id, ct), PlanningData.Now), PlanContent.From(PlanningData.Proposal), null);
        (await repository.SaveFinishedRunAsync(run.Id, ct)).ShouldBeTrue();
        (await FindAsync(run.Id, _owner, ct)).Status.ShouldBe(PlanningRunStatus.PlanReady);
        (await repository.HasCheckpointAsync(run.Id, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Saving_a_finished_run_without_checkpoints_is_fine()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull().CompletePlan(PlanningData.Now);

        await repository.SaveFinishedRunAsync(run.Id, ct);

        (await FindAsync(run.Id, _owner, ct)).Status.ShouldBe(PlanningRunStatus.PlanReady);
    }

    [Fact]
    public async Task A_proposed_blueprint_is_read_back_whole_and_is_not_approved_yet()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        StoredBlueprint stored = (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldNotBeNull();

        Describe(stored.Proposed).ShouldBe(Describe(PlanningData.Blueprint));
        stored.Approved.ShouldBeNull();
        stored.ApprovedAt.ShouldBeNull();
    }

    [Fact]
    public async Task The_external_tool_usage_of_a_proposed_blueprint_is_read_back_and_an_old_blueprint_has_none()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);
        var usage = new ExternalToolUsage("SolutionArchitect", [new ExternalSourceUsage("Learn", 2, 0, 0, false)]);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            await repository.StoreProposedBlueprintAsync(run.Id, new TechBlueprint(PlanningData.Blueprint.Choices) { ExternalTools = usage }, ct);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        StoredBlueprint stored = (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldNotBeNull();

        JsonSerializer.Serialize(stored.Proposed.ExternalTools).ShouldBe(JsonSerializer.Serialize(usage));
        PlanningData.Blueprint.ExternalTools.ShouldBeNull();
    }

    [Fact]
    public async Task An_approved_blueprint_is_stored_next_to_the_proposed_one()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);
        TechBlueprint approved = new([PlanningData.Blueprint.Choices[0]]);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            await repository.StoreApprovedBlueprintAsync(run.Id, approved, PlanningData.Now, ct);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        StoredBlueprint stored = (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldNotBeNull();

        Describe(stored.Proposed).ShouldBe(Describe(PlanningData.Blueprint));
        Describe(stored.Approved.ShouldNotBeNull()).ShouldBe(Describe(approved));
        stored.ApprovedAt.ShouldBe(PlanningData.Now);
    }

    [Fact]
    public async Task Proposing_again_replaces_the_blueprint_and_drops_an_earlier_approval()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);
        TechBlueprint second = new([PlanningData.Blueprint.Choices[1]]);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            await repository.StoreApprovedBlueprintAsync(run.Id, PlanningData.Blueprint, PlanningData.Now, ct);
            await repository.SaveChangesAsync(ct);
        }

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            await repository.StoreProposedBlueprintAsync(run.Id, second, ct);
            await repository.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        StoredBlueprint stored = (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldNotBeNull();
        Describe(stored.Proposed).ShouldBe(Describe(second));
        stored.Approved.ShouldBeNull();
        stored.ApprovedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Approving_without_a_proposed_blueprint_is_a_programming_error()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            Repository(context).StoreApprovedBlueprintAsync(run.Id, PlanningData.Blueprint, PlanningData.Now, ct));
    }

    [Fact]
    public async Task A_blueprint_stored_before_diagrams_loads_without_a_context()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);
        const string LegacyJson = """
            {"choices":[{"layer":"Backend","technology":"Go","skillName":"Go","skillKey":"GO","origin":"Recommended","poolHolderCount":0,"potentialGap":true,"rationale":"Chosen.","evidence":[],"replaces":null}]}
            """;
        await using (PlanForgeDbContext writing = database.CreateContext(_owner))
        {
            await writing.Database.ExecuteSqlRawAsync(
                "UPDATE \"PlanningRunBlueprints\" SET \"ProposedJson\" = {0}::jsonb WHERE \"RunId\" = {1}", [LegacyJson, run.Id.Value], ct);
        }
        await using PlanForgeDbContext reading = database.CreateContext(_owner);

        TechBlueprint proposed = (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldNotBeNull().Proposed;

        proposed.Context.ShouldBeNull();
        proposed.Choices.ShouldHaveSingleItem().Kind.ShouldBe(ContainerKind.Other);
        proposed.Choices[0].Responsibility.ShouldBe("");
    }

    [Fact]
    public async Task A_blueprint_with_a_diagram_context_round_trips()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        Evidence quote = PlanningData.Blueprint.Choices[0].Evidence[0];
        TechBlueprint blueprint = new(
        [
            PlanningData.Blueprint.Choices[0] with { Kind = ContainerKind.Database, Responsibility = "Stores invoices." },
        ])
        {
            Context = new SystemContext(
                [new ContextPerson("Clerk", "Enters invoices.", [quote])],
                [new ExternalSystem("Bank", "Pays invoices.", [quote])],
                [new Relationship(new DiagramElementRef(DiagramElementKind.Person, "Clerk"), new DiagramElementRef(DiagramElementKind.Container, "Database"), "Enters")]),
        };
        await using (PlanForgeDbContext writing = database.CreateContext(_owner))
        {
            var repository = Repository(writing);
            await repository.StoreProposedBlueprintAsync(run.Id, blueprint, ct);
            await repository.SaveChangesAsync(ct);
        }
        await using PlanForgeDbContext reading = database.CreateContext(_owner);

        TechBlueprint proposed = (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldNotBeNull().Proposed;

        proposed.Choices[0].Kind.ShouldBe(ContainerKind.Database);
        proposed.Choices[0].Responsibility.ShouldBe("Stores invoices.");
        SystemContext context = proposed.Context.ShouldNotBeNull();
        context.People.ShouldHaveSingleItem().Name.ShouldBe("Clerk");
        context.ExternalSystems.ShouldHaveSingleItem().Name.ShouldBe("Bank");
        Relationship arrow = context.Relationships.ShouldHaveSingleItem();
        arrow.From.Kind.ShouldBe(DiagramElementKind.Person);
        arrow.To.Name.ShouldBe("Database");
        arrow.Label.ShouldBe("Enters");
    }

    [Fact]
    public async Task Another_owner_cannot_read_a_blueprint_and_a_run_without_one_has_none()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);
        await using PlanForgeDbContext stranger = database.CreateContext(TestOwners.Fresh());
        await using PlanForgeDbContext owner = database.CreateContext(_owner);

        (await Repository(stranger).FindBlueprintAsync(run.Id, ct)).ShouldBeNull();
        (await Repository(owner).FindBlueprintAsync(DomainRunId.New(), ct)).ShouldBeNull();
    }

    [Fact]
    public async Task The_latest_run_of_a_project_is_the_newest_one_and_is_private_to_its_owner()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun older = PlanningRun.Start(_owner, project.Id, [DocumentId.New()], 3, 1, PlanningData.Now).Value;
        older.Fail("Unexpected", "Stopped.", PlanningData.Now);
        PlanningRun newer = PlanningRun.Start(_owner, project.Id, [DocumentId.New()], 3, 1, PlanningData.Now.AddMinutes(5)).Value;
        await PlanningData.SaveAsync(database, _owner, older, ct);
        await PlanningData.SaveAsync(database, _owner, newer, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        await using PlanForgeDbContext stranger = database.CreateContext(TestOwners.Fresh());

        (await Repository(context).FindLatestAsync(project.Id, ct)).ShouldNotBeNull().Id.ShouldBe(newer.Id);
        (await Repository(stranger).FindLatestAsync(project.Id, ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_run_deletes_its_blueprint()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunWithProposedBlueprintAsync(ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            await context.PlanningRuns.Where(existing => existing.Id == run.Id).ExecuteDeleteAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        (await Repository(reading).FindBlueprintAsync(run.Id, ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_project_deletes_its_runs_digests_and_checkpoints()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await SaveCheckpointAsync(run.Id, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            Repository(context).AddDigest(run.Id, PlanningData.Digest);
            await context.SaveChangesAsync(ct);
        }

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            await context.Projects.Where(existing => existing.Id == project.Id).ExecuteDeleteAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        (await reading.PlanningRuns.CountAsync(ct)).ShouldBe(0);
        (await reading.WorkflowCheckpoints.CountAsync(ct)).ShouldBe(0);
        (await Repository(reading).FindDigestAsync(run.Id, ct)).ShouldBeNull();
    }

    [Fact]
    public async Task A_team_scope_is_read_back_with_its_teams_names_and_members()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        TeamId teamId = TeamId.New();
        MemberId memberId = MemberId.New();
        PlanningScope scope = PlanningScope.ForTeams([teamId], ["Platform"], [memberId]).Value;
        PlanningRun run = PlanningRun.Start(_owner, project.Id, [DocumentId.New()], 3, 1, PlanningData.Now, scope).Value;
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Scope.Mode.ShouldBe(PlanningScopeMode.Teams);
        loaded.Scope.TeamIds.ShouldBe([teamId]);
        loaded.Scope.TeamNames.ShouldBe(["Platform"]);
        loaded.Scope.MemberIds.ShouldBe([memberId]);
    }

    [Fact]
    public async Task A_run_started_without_a_scope_reads_back_as_the_entire_pool()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Scope.Mode.ShouldBe(PlanningScopeMode.EntirePool);
        loaded.Scope.MemberIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_run_row_from_before_the_scope_column_existed_reads_back_as_the_entire_pool()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            await context.Database.ExecuteSqlAsync($"""UPDATE "PlanningRuns" SET "Scope" = DEFAULT WHERE "Id" = {run.Id.Value}""", ct);
        }

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Scope.Mode.ShouldBe(PlanningScopeMode.EntirePool);
    }

    [Fact]
    public async Task Scopes_are_found_by_run_and_another_owner_finds_none()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningScope scope = PlanningScope.ForTeams([TeamId.New()], ["Data"], [MemberId.New()]).Value;
        PlanningRun scoped = PlanningRun.Start(_owner, project.Id, [DocumentId.New()], 3, 1, PlanningData.Now, scope).Value;
        await PlanningData.SaveAsync(database, _owner, scoped, ct);

        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            var found = await Repository(context).FindScopesAsync([scoped.Id], ct);
            found[scoped.Id].TeamNames.ShouldBe(["Data"]);
        }

        await using PlanForgeDbContext other = database.CreateContext(TestOwners.Fresh());
        (await Repository(other).FindScopesAsync([scoped.Id], ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Deleting_a_team_leaves_the_team_names_in_the_scope_of_its_runs()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        Team team = Team.Create(_owner, TeamName.Create("Platform").Value);
        await using (PlanForgeDbContext setup = database.CreateContext(_owner))
        {
            setup.Teams.Add(team);
            await setup.SaveChangesAsync(ct);
        }

        PlanningScope scope = PlanningScope.ForTeams([team.Id], ["Platform"], [MemberId.New()]).Value;
        PlanningRun run = PlanningRun.Start(_owner, project.Id, [DocumentId.New()], 3, 1, PlanningData.Now, scope).Value;
        await PlanningData.SaveAsync(database, _owner, run, ct);

        await using (PlanForgeDbContext deleting = database.CreateContext(_owner))
        {
            deleting.Teams.Remove(await deleting.Teams.SingleAsync(row => row.Id == team.Id, ct));
            await deleting.SaveChangesAsync(ct);
        }

        await using PlanForgeDbContext reading = database.CreateContext(_owner);
        (await reading.Teams.CountAsync(ct)).ShouldBe(0);
        (await Repository(reading).FindScopesAsync([run.Id], ct))[run.Id].TeamNames.ShouldBe(["Platform"]);
        (await FindAsync(run.Id, _owner, ct)).Scope.TeamNames.ShouldBe(["Platform"]);
    }

    private static string[] Describe(TechBlueprint blueprint) =>
        [.. blueprint.Choices.Select(choice => $"{choice.Layer}|{choice.Technology}|{choice.Origin}|{choice.PotentialGap}|{choice.Replaces?.Technology}|{choice.Evidence.Count}")];

    private async Task<PlanningRun> SaveRunWithProposedBlueprintAsync(CancellationToken ct)
    {
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        await repository.StoreProposedBlueprintAsync(run.Id, PlanningData.Blueprint, ct);
        await repository.SaveChangesAsync(ct);
        return run;
    }

    private async Task SaveCheckpointAsync(DomainRunId runId, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(_owner);
        context.WorkflowCheckpoints.Add(WorkflowCheckpoint.Create(_owner, runId, "cp-1", null, "{}", PlanningData.Now));
        await context.SaveChangesAsync(ct);
    }

    private async Task<PlanningRun> FindAsync(DomainRunId id, UserId owner, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(owner);
        return (await Repository(context).FindAsync(id, ct)).ShouldNotBeNull();
    }

    private static PlanningRunRepository Repository(PlanForgeDbContext context) =>
        new(context, new FakeTimeProvider(PlanningData.Now));
}

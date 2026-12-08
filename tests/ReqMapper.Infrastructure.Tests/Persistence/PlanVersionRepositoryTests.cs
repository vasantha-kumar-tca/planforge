using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class PlanVersionRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly RiskPolicy _frozenPolicy = new(85m, 5);

    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_version_is_read_back_with_its_whole_content()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        PlanContent content = Content();
        await AddAsync(version, content, ct);

        StoredPlanVersion loaded = await FindAsync(project.Id, version.Id, ct);

        loaded.Version.Number.ShouldBe(1);
        loaded.Version.RunId.ShouldBe(run.Id);
        loaded.Version.CreatedAt.ShouldBe(PlanningData.Now);
        loaded.Version.BasedOnVersionId.ShouldBeNull();
        loaded.Version.EstimateChange.ShouldBeNull();
        // Records compare lists by reference, so the whole content is compared as JSON.
        JsonSerializer.Serialize(loaded.Content).ShouldBe(JsonSerializer.Serialize(content));
        loaded.Content.Tasks[1].DependsOn.ShouldBe(["T1"]);
        loaded.Content.Epics.Select(epic => epic.Description).ShouldBe(["Customers receive invoices.", null]);
        loaded.Content.Stories.Select(story => story.StoryId).ShouldBe(["S1.1", "S1.10"]);
        loaded.Content.Tasks.Select(task => task.StoryId).ShouldBe(["S1.1", "S1.10"]);
        loaded.Content.Allocation.StoryOwners.ShouldHaveSingleItem().StoryId.ShouldBe("S1.1");
    }

    [Fact]
    public async Task A_later_version_keeps_what_it_is_based_on_and_the_edit_that_made_it()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        PlanVersion second = first.CreateNext(new EstimateChange("T1", 20m, 30.5m), PlanningData.Now.AddHours(1));
        await AddAsync(first, Content(), ct);
        await AddAsync(second, Content(), ct);

        StoredPlanVersion loaded = await FindAsync(project.Id, second.Id, ct);

        loaded.Version.Number.ShouldBe(2);
        loaded.Version.BasedOnVersionId.ShouldBe(first.Id);
        loaded.Version.EstimateChange.ShouldBe(new EstimateChange("T1", 20m, 30.5m));
    }

    [Fact]
    public async Task The_latest_version_is_the_one_with_the_highest_number()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        PlanVersion second = first.CreateNext(new EstimateChange("T1", 20m, 30m), PlanningData.Now);
        await AddAsync(second, Content(), ct);
        await AddAsync(first, Content(), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        StoredPlanVersion latest = (await new PlanVersionRepository(context).FindLatestAsync(project.Id, ct)).ShouldNotBeNull();

        latest.Version.Id.ShouldBe(second.Id);
    }

    [Fact]
    public async Task A_project_without_versions_has_no_latest_and_its_next_number_is_one()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, _) = await SaveProjectWithRunAsync(ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = new PlanVersionRepository(context);

        (await repository.FindLatestAsync(project.Id, ct)).ShouldBeNull();
        (await repository.NextNumberAsync(project.Id, ct)).ShouldBe(1);
    }

    [Fact]
    public async Task The_next_number_is_one_more_than_the_highest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(first, Content(), ct);
        await AddAsync(first.CreateNext(new EstimateChange("T1", 20m, 30m), PlanningData.Now), Content(), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);

        (await new PlanVersionRepository(context).NextNumberAsync(project.Id, ct)).ShouldBe(3);
    }

    [Fact]
    public async Task A_second_version_with_the_same_number_is_refused_without_an_error()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(first, Content(), ct);
        PlanVersion loser = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = new PlanVersionRepository(context);
        bool added = await repository.TryAddAsync(loser, Content(), ct);

        added.ShouldBeFalse();
        (await repository.NextNumberAsync(project.Id, ct)).ShouldBe(2);
    }

    [Fact]
    public async Task Another_owner_cannot_find_the_version()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);

        await using ReqMapperDbContext context = database.CreateContext(TestOwners.Fresh());
        var repository = new PlanVersionRepository(context);

        (await repository.FindAsync(project.Id, version.Id, ct)).ShouldBeNull();
        (await repository.FindLatestAsync(project.Id, ct)).ShouldBeNull();
    }

    [Fact]
    public async Task A_version_made_by_pins_keeps_the_pin_changes_and_the_suggestion()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        Guid asha = Guid.NewGuid();
        Guid ben = Guid.NewGuid();
        PlanVersion second = first.CreateNextWithPins([new PinChange("T1", null, asha), new PinChange("T2", asha, ben)], "SG1", PlanningData.Now.AddHours(1));
        await AddAsync(first, Content(), ct);
        await AddAsync(second, Content() with { Pins = [new TaskPin("T1", new MemberId(asha))] }, ct);

        StoredPlanVersion loaded = await FindAsync(project.Id, second.Id, ct);

        loaded.Version.PinChanges.ShouldNotBeNull().ShouldBe([new PinChange("T1", null, asha), new PinChange("T2", asha, ben)]);
        loaded.Version.AppliedSuggestionId.ShouldBe("SG1");
        loaded.Version.EstimateChange.ShouldBeNull();
        loaded.Content.Pins.ShouldHaveSingleItem().ShouldBe(new TaskPin("T1", new MemberId(asha)));
        (await FindAsync(project.Id, first.Id, ct)).Version.PinChanges.ShouldBeNull();
    }

    [Fact]
    public async Task A_restored_version_keeps_the_version_it_copied()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        PlanVersion second = first.CreateNext(new EstimateChange("T1", 20m, 30m), PlanningData.Now.AddHours(1));
        PlanVersion third = second.CreateRestoredFrom(first, PlanningData.Now.AddHours(2));
        await AddAsync(first, Content(), ct);
        await AddAsync(second, Content(), ct);
        await AddAsync(third, Content(), ct);

        StoredPlanVersion loaded = await FindAsync(project.Id, third.Id, ct);

        loaded.Version.RestoredFrom.ShouldBe(new RestoredFrom(first.Id, 1));
        loaded.Version.Origin.ShouldBe(PlanVersionOrigin.Restore);
        loaded.Version.BasedOnVersionId.ShouldBe(second.Id);
        (await FindAsync(project.Id, second.Id, ct)).Version.RestoredFrom.ShouldBeNull();
    }

    [Fact]
    public async Task The_versions_of_a_project_are_listed_newest_first_with_their_history()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        PlanVersion second = first.CreateNext(new EstimateChange("T1", 20m, 30m), PlanningData.Now);
        PlanVersion third = second.CreateRestoredFrom(first, PlanningData.Now);
        await AddAsync(second, Content(), ct);
        await AddAsync(first, Content(), ct);
        await AddAsync(third, Content(), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        IReadOnlyList<PlanVersionHistoryEntry> versions = await new PlanVersionRepository(context).ListAsync(project.Id, ct);

        versions.Select(version => version.Number).ShouldBe([3, 2, 1]);
        versions.Select(version => version.Origin).ShouldBe([PlanVersionOrigin.Restore, PlanVersionOrigin.EstimateEdit, PlanVersionOrigin.PlanningRun]);
        versions[0].RestoredFrom.ShouldBe(new RestoredFrom(first.Id, 1));
        versions[1].EstimateChange.ShouldBe(new EstimateChange("T1", 20m, 30m));
        versions[1].BasedOnVersionId.ShouldBe(first.Id);
    }

    [Fact]
    public async Task The_history_list_keeps_pin_changes_and_never_reads_the_plan_content()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        PlanVersion second = first.CreateNextWithPins([new PinChange("T1", null, Guid.NewGuid())], "SG1", PlanningData.Now.AddHours(1));
        await AddAsync(first, Content(), ct);
        await AddAsync(second, Content(), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = new PlanVersionRepository(context);
        IReadOnlyList<PlanVersionHistoryEntry> versions = await repository.ListAsync(project.Id, ct);

        versions[0].PinChangeCount.ShouldBe(1);
        versions[0].AppliedSuggestionId.ShouldBe("SG1");
        versions[0].Origin.ShouldBe(PlanVersionOrigin.AppliedSuggestion);
        string sql = repository.HistoryQuery(project.Id).ToQueryString();
        sql.ShouldNotContain("\"Content\"");
        sql.ShouldNotContain("\"Commentary\"");
        sql.ShouldNotContain("\"RiskReview\"");
    }

    [Fact]
    public async Task A_project_without_versions_lists_none_and_another_owner_sees_none()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);

        await using (ReqMapperDbContext empty = database.CreateContext(_owner))
        {
            (await new PlanVersionRepository(empty).ListAsync(project.Id, ct)).ShouldBeEmpty();
        }

        await AddAsync(PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now), Content(), ct);

        await using ReqMapperDbContext other = database.CreateContext(TestOwners.Fresh());
        (await new PlanVersionRepository(other).ListAsync(project.Id, ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_plan_stored_before_pins_existed_reads_back_with_no_pins()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            Guid id = version.Id.Value;
            await context.Database.ExecuteSqlAsync($"UPDATE \"PlanVersions\" SET \"Content\" = \"Content\" - {"pins"} WHERE \"Id\" = {id}", ct);
        }

        StoredPlanVersion loaded = await FindAsync(project.Id, version.Id, ct);

        loaded.Content.Pins.ShouldBeEmpty();
        loaded.Content.Tasks.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_version_made_by_what_if_keeps_its_changes_and_the_placeholders()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        Guid rahul = Guid.NewGuid();
        Guid placeholder = Guid.NewGuid();
        WhatIfChange[] changes =
        [
            WhatIfChange.Leave(rahul, 80m, 2m),
            WhatIfChange.AddPlaceholder(placeholder, "Senior Angular developer", 40m),
            WhatIfChange.Pin("T1", placeholder),
        ];
        PlanVersion second = first.CreateNextWithWhatIf(changes, PlanningData.Now.AddHours(1));
        await AddAsync(first, Content(), ct);
        await AddAsync(second, Content() with { Placeholders = [new PlanPlaceholder(new MemberId(placeholder), "Senior Angular developer")] }, ct);

        StoredPlanVersion loaded = await FindAsync(project.Id, second.Id, ct);

        loaded.Version.WhatIfChanges.ShouldBe(changes);
        loaded.Version.Origin.ShouldBe(PlanVersionOrigin.WhatIf);
        loaded.Content.Placeholders.ShouldHaveSingleItem().ShouldBe(new PlanPlaceholder(new MemberId(placeholder), "Senior Angular developer"));
        (await FindAsync(project.Id, first.Id, ct)).Version.WhatIfChanges.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_history_list_carries_the_what_if_changes()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion first = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        WhatIfChange[] changes = [WhatIfChange.RemoveMember(Guid.NewGuid())];
        await AddAsync(first, Content(), ct);
        await AddAsync(first.CreateNextWithWhatIf(changes, PlanningData.Now.AddHours(1)), Content(), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        IReadOnlyList<PlanVersionHistoryEntry> versions = await new PlanVersionRepository(context).ListAsync(project.Id, ct);

        versions[0].Origin.ShouldBe(PlanVersionOrigin.WhatIf);
        versions[0].WhatIfChanges.ShouldBe(changes);
        versions[1].WhatIfChanges.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_plan_stored_before_what_if_existed_reads_back_with_no_placeholders()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            Guid id = version.Id.Value;
            await context.Database.ExecuteSqlAsync($"UPDATE \"PlanVersions\" SET \"Content\" = \"Content\" - {"placeholders"} WHERE \"Id\" = {id}", ct);
        }

        (await FindAsync(project.Id, version.Id, ct)).Content.Placeholders.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_version_has_no_commentary_until_one_is_stored()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);

        (await FindAsync(project.Id, version.Id, ct)).Commentary.ShouldBeNull();
    }

    [Fact]
    public async Task The_commentary_is_stored_once_and_the_first_review_wins()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);
        var member = new MemberId(Guid.NewGuid());
        var first = new AllocationReview(
            [new AllocationExplanation("T1", member, "First.")],
            [new AcceptedSuggestion("SG1", new SuggestedChange([new TaskPin("T2", member)], "Reason."), [new MemberHoursChange(member, 0m, 12.25m)], ["T2"], [new MovedTask("T1", member)])],
            [new RejectedSuggestion(new SuggestedChange([new TaskPin("T9", member)], "Nope."), RejectionReason.UnknownTask, "T9")]);
        var second = new AllocationReview([new AllocationExplanation("T1", null, "Second.")], [], []);

        bool storedFirst = await SetCommentaryAsync(project.Id, version.Id, first, ct);
        bool storedSecond = await SetCommentaryAsync(project.Id, version.Id, second, ct);

        storedFirst.ShouldBeTrue();
        storedSecond.ShouldBeFalse();
        JsonSerializer.Serialize((await FindAsync(project.Id, version.Id, ct)).Commentary).ShouldBe(JsonSerializer.Serialize(first));
    }

    [Fact]
    public async Task Another_owner_cannot_store_commentary_on_the_version()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);
        var review = new AllocationReview([], [], []);

        await using (ReqMapperDbContext other = database.CreateContext(TestOwners.Fresh()))
        {
            (await new PlanVersionRepository(other).TrySetCommentaryAsync(project.Id, version.Id, review, ct)).ShouldBeFalse();
        }

        (await FindAsync(project.Id, version.Id, ct)).Commentary.ShouldBeNull();
    }

    [Fact]
    public async Task A_version_has_no_risk_review_or_risk_policy_until_they_are_stored()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);

        StoredPlanVersion loaded = await FindAsync(project.Id, version.Id, ct);

        loaded.RiskReview.ShouldBeNull();
        loaded.Content.RiskPolicy.ShouldBeNull();
    }

    [Fact]
    public async Task A_risk_review_and_the_risk_policy_saved_with_a_new_version_are_read_back()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        var member = new MemberId(Guid.NewGuid());
        var review = new RiskReview([new RiskNarrative("R1", "Grow Asha.", RecommendationKind.Upskill, member)]);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            new PlanVersionRepository(context).Add(version, Content() with { RiskPolicy = new RiskPolicy(90m, 4) }, review);
            await context.SaveChangesAsync(ct);
        }

        StoredPlanVersion loaded = await FindAsync(project.Id, version.Id, ct);

        JsonSerializer.Serialize(loaded.RiskReview).ShouldBe(JsonSerializer.Serialize(review));
        loaded.Content.RiskPolicy.ShouldBe(new RiskPolicy(90m, 4));
    }

    [Fact]
    public async Task The_external_tool_usage_of_a_risk_review_is_read_back()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        var usage = new ExternalToolUsage("GapRiskReviewer", [new ExternalSourceUsage("Learn", 3, 1, 1, false)]);
        var review = new RiskReview([new RiskNarrative("R1", "Grow Asha.", null, null)]) { ExternalTools = usage };
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            new PlanVersionRepository(context).Add(version, Content(), review);
            await context.SaveChangesAsync(ct);
        }

        RiskReview? loaded = (await FindAsync(project.Id, version.Id, ct)).RiskReview;

        JsonSerializer.Serialize(loaded.ShouldNotBeNull().ExternalTools).ShouldBe(JsonSerializer.Serialize(usage));
    }

    [Fact]
    public async Task A_risk_review_stored_before_external_tool_usage_existed_reads_back_without_usage()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        var review = new RiskReview([new RiskNarrative("R1", "Grow Asha.", null, null)]);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            new PlanVersionRepository(context).Add(version, Content(), review);
            await context.SaveChangesAsync(ct);
        }

        RiskReview? loaded = (await FindAsync(project.Id, version.Id, ct)).RiskReview;

        loaded.ShouldNotBeNull().ExternalTools.ShouldBeNull();
    }

    [Fact]
    public async Task The_risk_review_is_stored_once_and_the_first_review_wins()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);
        var first = new RiskReview([new RiskNarrative("R1", "First.", null, null)]);
        var second = new RiskReview([new RiskNarrative("R1", "Second.", null, null)]);

        bool storedFirst = await SetRiskReviewAsync(project.Id, version.Id, first, ct);
        bool storedSecond = await SetRiskReviewAsync(project.Id, version.Id, second, ct);

        storedFirst.ShouldBeTrue();
        storedSecond.ShouldBeFalse();
        JsonSerializer.Serialize((await FindAsync(project.Id, version.Id, ct)).RiskReview).ShouldBe(JsonSerializer.Serialize(first));
    }

    [Fact]
    public async Task Storing_a_risk_review_also_stores_the_content_with_the_policy_it_was_made_with()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);

        await SetRiskReviewAsync(project.Id, version.Id, new RiskReview([]), ct);

        (await FindAsync(project.Id, version.Id, ct)).Content.RiskPolicy.ShouldBe(_frozenPolicy);
    }

    [Fact]
    public async Task A_risk_review_that_loses_the_race_does_not_change_the_stored_policy()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            new PlanVersionRepository(context).Add(version, Content() with { RiskPolicy = new RiskPolicy(90m, 4) }, new RiskReview([]));
            await context.SaveChangesAsync(ct);
        }

        bool stored = await SetRiskReviewAsync(project.Id, version.Id, new RiskReview([]), ct);

        stored.ShouldBeFalse();
        (await FindAsync(project.Id, version.Id, ct)).Content.RiskPolicy.ShouldBe(new RiskPolicy(90m, 4));
    }

    [Fact]
    public async Task Another_owner_cannot_store_a_risk_review_on_the_version()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);

        await using (ReqMapperDbContext other = database.CreateContext(TestOwners.Fresh()))
        {
            (await new PlanVersionRepository(other).TrySetRiskReviewAsync(project.Id, version.Id, new RiskReview([]), Content(), ct)).ShouldBeFalse();
        }

        (await FindAsync(project.Id, version.Id, ct)).RiskReview.ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_the_project_deletes_its_versions()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        (Project project, PlanningRun run) = await SaveProjectWithRunAsync(ct);
        PlanVersion version = PlanVersion.CreateFirst(_owner, project.Id, run.Id, 1, PlanningData.Now);
        await AddAsync(version, Content(), ct);

        await using (ReqMapperDbContext deleting = database.CreateContext(_owner))
        {
            await deleting.Projects.Where(candidate => candidate.Id == project.Id).ExecuteDeleteAsync(ct);
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        (await reading.PlanVersions.CountAsync(candidate => candidate.Id == version.Id, ct)).ShouldBe(0);
    }

    private async Task<(Project Project, PlanningRun Run)> SaveProjectWithRunAsync(CancellationToken cancellationToken)
    {
        Project project = await PlanningData.SaveProjectAsync(database, _owner, cancellationToken);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, cancellationToken);
        return (project, run);
    }

    private async Task AddAsync(PlanVersion version, PlanContent content, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        new PlanVersionRepository(context).Add(version, content, null);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> SetCommentaryAsync(ProjectId projectId, PlanVersionId versionId, AllocationReview review, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        return await new PlanVersionRepository(context).TrySetCommentaryAsync(projectId, versionId, review, cancellationToken);
    }

    private async Task<bool> SetRiskReviewAsync(ProjectId projectId, PlanVersionId versionId, RiskReview review, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        return await new PlanVersionRepository(context).TrySetRiskReviewAsync(projectId, versionId, review, Content() with { RiskPolicy = _frozenPolicy }, cancellationToken);
    }

    private async Task<StoredPlanVersion> FindAsync(ProjectId projectId, PlanVersionId versionId, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        return (await new PlanVersionRepository(context).FindAsync(projectId, versionId, cancellationToken)).ShouldNotBeNull();
    }

    private static PlanContent Content()
    {
        var member = new MemberId(Guid.Parse("c1b2a3d4-0000-4000-8000-000000000001"));
        return new PlanContent(
            PlanningData.Blueprint,
            [new PlanEpic("E1", "Invoicing", "Customers receive invoices."), new PlanEpic("E2", "Reporting", null)],
            [new PlanStory("S1.1", "E1", "Create invoices", "One sentence."), new PlanStory("S1.10", "E1", "Invoice screens", null)],
            [new PlanTask("T1", "S1.1", "Build invoices", "Backend", "C#", "C#", 3, 20m, []), new PlanTask("T2", "S1.10", "Screens", "Frontend", "Angular", "ANGULAR", 2, 12.25m, ["T1"])],
            new AllocationResult(
                [new Assignment("T1", member, 20m)],
                [new UnassignedTask("T2", UnassignedReason.InsufficientCapacity)],
                [new MemberLoad(member, 256m, 20m)],
                [new StoryOwner("S1.1", member, 20m)]),
            new PoolAvailability([new MemberAvailability(member, [new SkillLevel("C#", 5)], 40m, 0m)], []),
            new AllocationPolicy(0.8m, 4m, 400m),
            8);
    }
}

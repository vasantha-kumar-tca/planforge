using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanVersionPresenterTests
{
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly ISkillAliasGroupRepository _aliases = Substitute.For<ISkillAliasGroupRepository>();
    private readonly IPlanVersionRepository _plans = Substitute.For<IPlanVersionRepository>();
    private readonly PlanVersionPresenter _presenter;

    public PlanVersionPresenterTests()
    {
        _aliases.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _presenter = new PlanVersionPresenter(_members, _aliases, _plans, FakePlanningRunScopes.Empty(), PlanRiskFinderBuilder.Create());
    }

    [Fact]
    public async Task Version_one_has_no_based_on_fields_and_no_estimate_change()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Number.ShouldBe(1);
        response.BasedOnVersionId.ShouldBeNull();
        response.BasedOnVersionNumber.ShouldBeNull();
        response.EstimateChange.ShouldBeNull();
        response.ProjectWeeks.ShouldBe(8);
    }

    [Fact]
    public async Task A_placeholder_is_listed_with_its_label_capacity_and_skill_names()
    {
        var placeholderId = new ReqMapper.Agents.Abstractions.Matching.MemberId(Guid.NewGuid());
        StoredPlanVersion stored = PlanVersionBuilder.First();
        stored = stored with
        {
            Content = stored.Content with
            {
                Pool = stored.Content.Pool with
                {
                    Members = [.. stored.Content.Pool.Members, new ReqMapper.Agents.Abstractions.Matching.MemberAvailability(placeholderId, [new ReqMapper.Agents.Abstractions.Matching.SkillLevel("C#", 4)], 30m, 0m)],
                },
                Placeholders = [new PlanPlaceholder(placeholderId, "Senior C# dev")],
            },
        };

        PlanVersionResponse response = await _presenter.ViewAsync(stored, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        PlanPlaceholderResponse placeholder = response.Placeholders.ShouldHaveSingleItem();
        (placeholder.MemberId, placeholder.Label, placeholder.WeeklyCapacity).ShouldBe((placeholderId.Value, "Senior C# dev", 30m));
        placeholder.Skills.ShouldBe(["C#"]);
    }

    [Fact]
    public async Task A_later_version_says_which_version_and_which_edit_it_comes_from()
    {
        StoredPlanVersion first = PlanVersionBuilder.First();
        PlanVersion second = first.Version.CreateNext(new EstimateChange("T1", 20m, 30m), ProjectBuilder.Now);

        PlanVersionResponse response = await _presenter.ViewAsync(
            first with { Version = second }, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.BasedOnVersionId.ShouldBe(first.Version.Id.Value);
        response.BasedOnVersionNumber.ShouldBe(1);
        response.EstimateChange.ShouldBe(new EstimateChangeResponse("T1", 20m, 30m));
    }

    [Fact]
    public async Task Tasks_carry_their_assignments_or_the_reason_they_have_none()
    {
        TeamMember member = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([member]);

        PlanVersionResponse response = await _presenter.ViewAsync(
            PlanVersionBuilder.First(memberId: member.Id.Value), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        PlanTaskResponse assigned = response.Tasks.Single(task => task.TaskId == "T1");
        assigned.Assignments.ShouldHaveSingleItem().ShouldBe(new TaskAssignmentResponse(member.Id.Value, "Asha", 20m));
        assigned.UnassignedReason.ShouldBeNull();
        PlanTaskResponse unassigned = response.Tasks.Single(task => task.TaskId == "T2");
        unassigned.Assignments.ShouldBeEmpty();
        unassigned.UnassignedReason.ShouldBe("NoQualifiedMember");
    }

    [Fact]
    public async Task A_member_deleted_since_has_no_name()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Members.ShouldHaveSingleItem().MemberName.ShouldBeNull();
        response.Tasks[0].Assignments.ShouldHaveSingleItem().MemberName.ShouldBeNull();
    }

    [Fact]
    public async Task Utilisation_is_assigned_over_available_rounded_to_one_decimal()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        MemberUtilisationResponse member = response.Members.ShouldHaveSingleItem();
        member.AvailableHours.ShouldBe(256m);
        member.AssignedHours.ShouldBe(20m);
        member.UtilisationPercent.ShouldBe(7.8m);
    }

    [Fact]
    public async Task Utilisation_is_null_when_the_member_has_no_available_hours()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(
            PlanVersionBuilder.First(available: 0m), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Members.ShouldHaveSingleItem().UtilisationPercent.ShouldBeNull();
    }

    [Fact]
    public async Task Totals_cover_the_whole_plan_and_keep_skill_gaps_apart_from_unassigned_tasks()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Totals.ShouldBe(new PlanTotalsResponse(2, 2, 3, 35m, 20m, 5m, 10m, 1, 1));
    }

    [Fact]
    public async Task Tasks_say_which_story_and_epic_they_belong_to_and_their_status()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Tasks.Select(task => (task.TaskId, task.StoryId, task.EpicId, task.Status)).ShouldBe(
        [
            ("T1", "S1.1", "E1", "Assigned"),
            ("T2", "S1.1", "E1", "SkillGap"),
            ("T3", "S2.1", "E2", "Unassigned"),
        ]);
    }

    [Fact]
    public async Task The_tree_has_the_epics_and_stories_with_their_roll_ups_owner_and_people()
    {
        TeamMember member = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([member]);

        PlanVersionResponse response = await _presenter.ViewAsync(
            PlanVersionBuilder.First(memberId: member.Id.Value), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Epics.Select(epic => epic.EpicId).ShouldBe(["E1", "E2"]);
        PlanEpicNodeResponse invoicing = response.Epics[0];
        invoicing.Description.ShouldBe("Create invoices.");
        invoicing.IsContext.ShouldBeFalse();
        invoicing.Rollup.ShouldBe(new PlanRollupResponse(2, 30m, 20m, 0m, 10m, 0, 1));
        invoicing.People.ShouldHaveSingleItem().ShouldBe(new NodePersonResponse(member.Id.Value, "Asha", 20m, 1));
        PlanStoryNodeResponse story = invoicing.Stories.ShouldHaveSingleItem();
        story.Owner.ShouldBe(new StoryOwnerResponse(member.Id.Value, "Asha", 20m));
        story.TaskIds.ShouldBe(["T1", "T2"]);
        PlanStoryNodeResponse unowned = response.Epics[1].Stories.ShouldHaveSingleItem();
        unowned.Owner.ShouldBeNull();
        unowned.People.ShouldBeEmpty();
        unowned.Rollup.ShouldBe(new PlanRollupResponse(1, 5m, 0m, 5m, 0m, 1, 0));
    }

    [Fact]
    public async Task Without_a_filter_the_filter_echo_matches_every_task()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Filter.ShouldBe(new PlanFilterResponse(null, null, null, null, 3));
    }

    [Fact]
    public async Task A_filter_narrows_the_tree_and_the_charts_but_not_the_totals_tasks_members_or_options()
    {
        PlanBreakdownFilter filter = new(null, null, "Frontend", PlanTaskStatus.SkillGap);

        PlanVersionResponse all = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);
        PlanVersionResponse filtered = await _presenter.ViewAsync(PlanVersionBuilder.First(), filter, TestContext.Current.CancellationToken);

        filtered.Filter.ShouldBe(new PlanFilterResponse(null, null, "Frontend", "SkillGap", 1));
        filtered.Epics.ShouldHaveSingleItem().Rollup.TaskCount.ShouldBe(1);
        filtered.Charts.HoursByLayer.ShouldHaveSingleItem().TotalHours.ShouldBe(10m);
        filtered.Totals.ShouldBe(all.Totals);
        filtered.Tasks.Count.ShouldBe(all.Tasks.Count);
        filtered.Members.ShouldBe(all.Members);
        filtered.FilterOptions.People.ShouldBe(all.FilterOptions.People);
        filtered.FilterOptions.Layers.ShouldBe(all.FilterOptions.Layers);
    }

    [Fact]
    public async Task A_filter_that_matches_nothing_has_no_nodes_and_no_chart_rows()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(
            PlanVersionBuilder.First(), new PlanBreakdownFilter("nothing like this", null, null, null), TestContext.Current.CancellationToken);

        response.Filter.MatchedTaskCount.ShouldBe(0);
        response.Epics.ShouldBeEmpty();
        response.Charts.HoursByEpic.ShouldBeEmpty();
        response.Charts.HoursByLayer.ShouldBeEmpty();
        response.Charts.HoursBySkill.ShouldBeEmpty();
        response.Totals.TaskCount.ShouldBe(3);
    }

    [Fact]
    public async Task Filter_options_cover_the_whole_plan_with_names_looked_up_now()
    {
        TeamMember member = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([member]);

        PlanVersionResponse response = await _presenter.ViewAsync(
            PlanVersionBuilder.First(memberId: member.Id.Value), new PlanBreakdownFilter("report", null, null, null), TestContext.Current.CancellationToken);

        response.FilterOptions.People.ShouldHaveSingleItem().ShouldBe(new MemberOptionResponse(member.Id.Value, "Asha"));
        response.FilterOptions.Layers.ShouldBe(["Backend", "Frontend"], ignoreOrder: true);
    }

    [Fact]
    public async Task People_load_names_a_member_by_the_current_name_and_a_deleted_one_by_none()
    {
        TeamMember member = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([member]);

        PlanVersionResponse named = await _presenter.ViewAsync(
            PlanVersionBuilder.First(memberId: member.Id.Value), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);
        PlanVersionResponse deleted = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        named.Charts.PeopleLoad.ShouldHaveSingleItem().MemberName.ShouldBe("Asha");
        deleted.Charts.PeopleLoad.ShouldHaveSingleItem().MemberName.ShouldBeNull();
    }

    [Fact]
    public async Task A_deleted_owner_has_no_name()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Epics[0].Stories[0].Owner.ShouldNotBeNull().MemberName.ShouldBeNull();
    }

    [Fact]
    public async Task A_pinned_task_names_the_member_it_is_pinned_to()
    {
        TeamMember member = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([member]);
        StoredPlanVersion stored = PlanVersionBuilder.WithPins(PlanVersionBuilder.First(memberId: member.Id.Value), ("T2", member.Id.Value));

        PlanVersionResponse response = await _presenter.ViewAsync(stored, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        PlanTaskResponse pinned = response.Tasks.Single(task => task.TaskId == "T2");
        pinned.PinnedMemberId.ShouldBe(member.Id.Value);
        pinned.PinnedMemberName.ShouldBe("Asha");
        response.Tasks.Single(task => task.TaskId == "T1").PinnedMemberId.ShouldBeNull();
    }

    [Fact]
    public async Task A_pin_to_a_member_deleted_since_has_an_id_and_no_name()
    {
        StoredPlanVersion stored = PlanVersionBuilder.WithPins(PlanVersionBuilder.First(), ("T2", PlanVersionBuilder.MemberId));

        PlanVersionResponse response = await _presenter.ViewAsync(stored, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        PlanTaskResponse pinned = response.Tasks.Single(task => task.TaskId == "T2");
        pinned.PinnedMemberId.ShouldBe(PlanVersionBuilder.MemberId);
        pinned.PinnedMemberName.ShouldBeNull();
    }

    [Fact]
    public async Task A_version_made_by_a_pin_lists_the_pin_changes_with_names_and_the_suggestion()
    {
        TeamMember asha = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([asha]);
        StoredPlanVersion first = PlanVersionBuilder.First(memberId: asha.Id.Value);
        Guid gone = Guid.NewGuid();
        PlanVersion second = first.Version.CreateNextWithPins([new PinChange("T2", gone, asha.Id.Value)], "SG2", ProjectBuilder.Now);

        PlanVersionResponse response = await _presenter.ViewAsync(first with { Version = second }, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.PinChanges.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(new PinChangeResponse("T2", gone, null, asha.Id.Value, "Asha"));
        response.AppliedSuggestionId.ShouldBe("SG2");
        response.EstimateChange.ShouldBeNull();
    }

    [Fact]
    public async Task A_version_made_by_an_estimate_has_no_pin_changes()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.PinChanges.ShouldBeNull();
        response.AppliedSuggestionId.ShouldBeNull();
    }

    [Theory]
    [InlineData(UnassignedReason.PinnedMemberNotQualified)]
    [InlineData(UnassignedReason.PinnedMemberOverCapacity)]
    public async Task A_task_left_unassigned_by_its_pin_is_unassigned_and_not_a_skill_gap(UnassignedReason reason)
    {
        StoredPlanVersion stored = PlanVersionBuilder.WithPins(PlanVersionBuilder.First(), ("T2", PlanVersionBuilder.MemberId));
        stored = stored with
        {
            Content = stored.Content with
            {
                Allocation = stored.Content.Allocation with { Unassigned = [new UnassignedTask("T2", reason)] },
            },
        };

        PlanVersionResponse all = await _presenter.ViewAsync(stored, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);
        PlanVersionResponse unassigned = await _presenter.ViewAsync(
            stored, new PlanBreakdownFilter(null, null, null, PlanTaskStatus.Unassigned), TestContext.Current.CancellationToken);
        PlanVersionResponse gaps = await _presenter.ViewAsync(
            stored, new PlanBreakdownFilter(null, null, null, PlanTaskStatus.SkillGap), TestContext.Current.CancellationToken);

        PlanTaskResponse task = all.Tasks.Single(candidate => candidate.TaskId == "T2");
        task.Status.ShouldBe("Unassigned");
        task.UnassignedReason.ShouldBe(reason.ToString());
        TaskIdsInTree(unassigned).ShouldContain("T2");
        TaskIdsInTree(gaps).ShouldNotContain("T2");
    }

    [Fact]
    public async Task The_assignee_filter_does_not_match_a_task_only_pinned_to_that_member()
    {
        StoredPlanVersion stored = PlanVersionBuilder.WithPins(PlanVersionBuilder.First(), ("T2", PlanVersionBuilder.MemberId));

        PlanVersionResponse response = await _presenter.ViewAsync(
            stored, new PlanBreakdownFilter(null, PlanVersionBuilder.MemberId, null, null), TestContext.Current.CancellationToken);

        TaskIdsInTree(response).ShouldBe(["T1"]);
    }

    [Fact]
    public async Task Commentary_is_not_requested_until_a_review_is_stored()
    {
        StoredPlanVersion stored = PlanVersionBuilder.First();

        PlanVersionResponse response = await _presenter.ViewAsync(stored, PlanBreakdownFilter.None, TestContext.Current.CancellationToken);

        response.Commentary.ShouldBe(new PlanCommentaryResponse(stored.Version.Id.Value, "NotRequested", [], [], []));
    }

    [Fact]
    public async Task Stored_commentary_is_ready_with_member_names_and_is_never_filtered()
    {
        TeamMember asha = MemberBuilder.Valid("Asha");
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns([asha]);
        var member = new ReqMapper.Agents.Abstractions.Matching.MemberId(asha.Id.Value);
        var review = new AllocationReview([new AllocationExplanation("T2", member, "Asha knows it.")], [], []);
        StoredPlanVersion stored = PlanVersionBuilder.First(memberId: asha.Id.Value) with { Commentary = review };

        PlanVersionResponse response = await _presenter.ViewAsync(
            stored, new PlanBreakdownFilter("nothing matches this", null, null, null), TestContext.Current.CancellationToken);

        response.Commentary.Status.ShouldBe("Ready");
        response.Commentary.Explanations.ShouldHaveSingleItem().ShouldBe(new CommentaryExplanationResponse("T2", asha.Id.Value, "Asha", "Asha knows it."));
    }

    private static IEnumerable<string> TaskIdsInTree(PlanVersionResponse response) =>
        response.Epics.SelectMany(epic => epic.Stories).SelectMany(story => story.TaskIds);
}

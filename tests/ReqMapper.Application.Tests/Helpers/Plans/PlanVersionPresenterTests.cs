using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanVersionPresenterTests
{
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly PlanVersionPresenter _presenter;

    public PlanVersionPresenterTests() => _presenter = new PlanVersionPresenter(_members);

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
}

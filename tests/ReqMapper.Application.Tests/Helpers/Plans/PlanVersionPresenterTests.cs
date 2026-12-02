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
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), TestContext.Current.CancellationToken);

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
            first with { Version = second }, TestContext.Current.CancellationToken);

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
            PlanVersionBuilder.First(memberId: member.Id.Value), TestContext.Current.CancellationToken);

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
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), TestContext.Current.CancellationToken);

        response.Members.ShouldHaveSingleItem().MemberName.ShouldBeNull();
        response.Tasks[0].Assignments.ShouldHaveSingleItem().MemberName.ShouldBeNull();
    }

    [Fact]
    public async Task Utilisation_is_assigned_over_available_rounded_to_one_decimal()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), TestContext.Current.CancellationToken);

        MemberUtilisationResponse member = response.Members.ShouldHaveSingleItem();
        member.AvailableHours.ShouldBe(256m);
        member.AssignedHours.ShouldBe(20m);
        member.UtilisationPercent.ShouldBe(7.8m);
    }

    [Fact]
    public async Task Utilisation_is_null_when_the_member_has_no_available_hours()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(
            PlanVersionBuilder.First(available: 0m), TestContext.Current.CancellationToken);

        response.Members.ShouldHaveSingleItem().UtilisationPercent.ShouldBeNull();
    }

    [Fact]
    public async Task Totals_cover_the_whole_plan_and_keep_skill_gaps_apart_from_unassigned_tasks()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), TestContext.Current.CancellationToken);

        response.Totals.ShouldBe(new PlanTotalsResponse(2, 2, 3, 35m, 20m, 5m, 10m, 1, 1));
    }

    [Fact]
    public async Task Tasks_say_which_story_and_epic_they_belong_to_and_their_status()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), TestContext.Current.CancellationToken);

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
            PlanVersionBuilder.First(memberId: member.Id.Value), TestContext.Current.CancellationToken);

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
    public async Task A_deleted_owner_has_no_name()
    {
        PlanVersionResponse response = await _presenter.ViewAsync(PlanVersionBuilder.First(), TestContext.Current.CancellationToken);

        response.Epics[0].Stories[0].Owner.ShouldNotBeNull().MemberName.ShouldBeNull();
    }
}

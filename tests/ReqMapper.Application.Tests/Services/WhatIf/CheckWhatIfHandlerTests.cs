using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Application.Services.WhatIf;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.WhatIf;

public sealed class CheckWhatIfHandlerTests
{
    private readonly WhatIfFixture _fixture = new();
    private Guid Rahul => _fixture.Rahul.Id.Value;

    [Fact]
    public async Task Leave_in_hours_is_kept_as_said()
    {
        WhatIfPreviewResponse preview = await CheckOk(new WhatIfChangeRequest(WhatIfChangeKinds.Leave, Rahul, null, 16m, null, null, null, null));

        preview.CanApply.ShouldBeTrue();
        preview.Changes.ShouldHaveSingleItem().LeaveHours.ShouldBe(16m);
    }

    [Fact]
    public async Task Leave_that_fills_the_whole_project_is_allowed_and_one_hour_more_is_rejected()
    {
        WhatIfPreviewResponse exact = await CheckOk(Leave(hours: 320m));
        WhatIfPreviewResponse over = await CheckOk(Leave(hours: 321m));

        exact.CanApply.ShouldBeTrue();
        over.CanApply.ShouldBeFalse();
        over.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.LeaveLongerThanProject));
    }

    [Fact]
    public async Task A_capacity_change_is_checked_against_the_policy_and_shows_the_old_and_new_hours()
    {
        WhatIfPreviewResponse good = await CheckOk(Capacity(30m));
        WhatIfPreviewResponse tooMuch = await CheckOk(Capacity(TestPolicy.MaximumHours + 1m));

        WhatIfChangeResponse change = good.Changes.ShouldHaveSingleItem();
        (change.FromWeeklyHours, change.ToWeeklyHours).ShouldBe((40m, 30m));
        tooMuch.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.CapacityOutOfRange));
    }

    [Fact]
    public async Task Leave_and_a_capacity_change_for_the_same_person_conflict()
    {
        WhatIfPreviewResponse preview = await CheckOk(Leave(weeks: 1m), Capacity(30m));

        preview.CanApply.ShouldBeFalse();
        preview.Changes.Select(change => change.RejectionReason).ShouldBe(
            [nameof(WhatIfRejectionReason.ConflictingChanges), nameof(WhatIfRejectionReason.ConflictingChanges)]);
    }

    [Fact]
    public async Task A_person_already_on_the_plan_cannot_be_added_again_and_a_pool_person_can()
    {
        TeamMember priya = MemberBuilder.Valid("Priya Nair");
        _fixture.Team = [_fixture.Rahul, priya];

        WhatIfPreviewResponse again = await CheckOk(Member(WhatIfChangeKinds.AddMember, Rahul));
        WhatIfPreviewResponse added = await CheckOk(Member(WhatIfChangeKinds.AddMember, priya.Id.Value));

        again.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.AlreadyOnPlan));
        added.CanApply.ShouldBeTrue();
        added.Changes.ShouldHaveSingleItem().MemberName.ShouldBe("Priya Nair");
    }

    [Fact]
    public async Task Leave_for_a_pool_person_who_is_not_on_the_plan_is_rejected()
    {
        TeamMember priya = MemberBuilder.Valid("Priya Nair");
        _fixture.Team = [_fixture.Rahul, priya];

        WhatIfPreviewResponse preview = await CheckOk(Leave(weeks: 1m, member: priya.Id.Value));

        preview.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.NotOnPlan));
    }

    [Fact]
    public async Task Removing_a_person_whose_tasks_cannot_move_lists_them_as_newly_unassigned_with_a_reason()
    {
        _fixture.AllocatorGives(0m, new UnassignedTask("T1", UnassignedReason.NoQualifiedMember));

        WhatIfPreviewResponse preview = await CheckOk(Member(WhatIfChangeKinds.RemoveMember, Rahul));

        preview.CanApply.ShouldBeTrue();
        WhatIfUnassignedTaskResponse gap = preview.Impact.ShouldNotBeNull().NewlyUnassignedTasks.ShouldHaveSingleItem();
        (gap.TaskId, gap.Reason).ShouldBe(("T1", UnassignedReason.NoQualifiedMember));
    }

    [Fact]
    public async Task A_placeholder_needs_a_label_hours_and_a_skill_and_is_otherwise_ready()
    {
        WhatIfChangeRequest good = Placeholder("Angular dev", 40m, new WhatIfPlaceholderSkillRequest("Angular", 4));

        (await CheckOk(good)).CanApply.ShouldBeTrue();
        (await CheckOk(good with { PlaceholderLabel = " " })).CanApply.ShouldBeFalse();
        (await CheckOk(good with { WeeklyHours = null })).CanApply.ShouldBeFalse();
        (await CheckOk(good with { PlaceholderSkills = [] })).CanApply.ShouldBeFalse();
        (await CheckOk(good with { PlaceholderSkills = [new WhatIfPlaceholderSkillRequest("Angular", 6)] })).CanApply.ShouldBeFalse();
        (await CheckOk(good with { WeeklyHours = TestPolicy.MaximumHours + 1m })).Changes.ShouldHaveSingleItem()
            .RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.CapacityOutOfRange));
    }

    [Fact]
    public async Task A_pin_the_allocator_cannot_keep_is_rejected_with_its_day_5_reason()
    {
        _fixture.AllocatorGives(20m, new UnassignedTask("T2", UnassignedReason.PinnedMemberNotQualified));
        WhatIfPreviewResponse notQualified = await CheckOk(Pin("T2", Rahul));

        _fixture.AllocatorGives(20m, new UnassignedTask("T2", UnassignedReason.PinnedMemberOverCapacity));
        WhatIfPreviewResponse overCapacity = await CheckOk(Pin("T2", Rahul));

        _fixture.AllocatorGives(20m, new UnassignedTask("T2", UnassignedReason.NoQualifiedMember));
        WhatIfPreviewResponse nobodyHoldsTheSkill = await CheckOk(Pin("T2", Rahul));

        notQualified.CanApply.ShouldBeFalse();
        notQualified.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.MemberNotQualified));
        overCapacity.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.ExceedsAvailableHours));
        nobodyHoldsTheSkill.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.MemberNotQualified));
    }

    [Fact]
    public async Task A_pin_to_a_person_who_qualifies_is_ready_and_names_the_task()
    {
        _fixture.AllocatorGives(30m);
        WhatIfPreviewResponse preview = await CheckOk(Pin("T2", Rahul));

        preview.CanApply.ShouldBeTrue();
        WhatIfChangeResponse change = preview.Changes.ShouldHaveSingleItem();
        (change.TaskId, change.TaskTitle, change.MemberName).ShouldBe(("T2", "Task T2", "Rahul Mehta"));
    }

    [Fact]
    public async Task Pinning_an_unknown_task_or_unpinning_an_unpinned_task_is_rejected()
    {
        WhatIfPreviewResponse unknown = await CheckOk(Pin("T99", Rahul));
        WhatIfPreviewResponse unpinned = await CheckOk(new WhatIfChangeRequest(WhatIfChangeKinds.Unpin, null, null, null, null, "T1", null, null));

        unknown.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.UnknownTask));
        unpinned.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.TaskNotPinned));
    }

    [Fact]
    public async Task Pinning_to_the_same_person_again_changes_nothing_and_is_rejected()
    {
        StoredPlanVersion pinned = PlanVersionBuilder.WithPins(_fixture.Stored, ("T1", Rahul));
        _fixture.Plans.FindAsync(_fixture.Stored.Version.ProjectId, _fixture.Stored.Version.Id, Arg.Any<CancellationToken>()).Returns(pinned);

        WhatIfPreviewResponse preview = await CheckOk(Pin("T1", Rahul));

        preview.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.PinUnchanged));
    }

    [Fact]
    public async Task Removing_a_person_and_pinning_to_them_in_one_message_conflict()
    {
        WhatIfPreviewResponse preview = await CheckOk(Member(WhatIfChangeKinds.RemoveMember, Rahul), Pin("T2", Rahul));

        preview.CanApply.ShouldBeFalse();
        preview.Changes.ShouldAllBe(change => change.RejectionReason == nameof(WhatIfRejectionReason.ConflictingChanges));
    }

    [Fact]
    public async Task One_rejected_change_stops_the_whole_set_from_being_applied()
    {
        WhatIfPreviewResponse preview = await CheckOk(Leave(weeks: 1m), Pin("T99", Rahul));

        preview.CanApply.ShouldBeFalse();
        preview.Changes.Select(change => change.Status).ShouldBe([WhatIfChangeStatuses.Ready, WhatIfChangeStatuses.Rejected]);
    }

    [Fact]
    public async Task A_check_on_a_version_that_is_not_the_latest_is_refused()
    {
        _fixture.Plans.NextNumberAsync(_fixture.Stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(5);

        Result<WhatIfPreviewResponse> result = await CheckAsync(Leave(weeks: 1m));

        result.Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.VersionNotCurrent);
    }

    [Fact]
    public async Task A_check_with_no_changes_too_many_changes_a_missing_change_or_a_leave_without_length_is_a_validation_error()
    {
        (await CheckAsync()).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangesRequired);
        (await CheckAsync([.. Enumerable.Repeat(Leave(weeks: 1m), WhatIfLimits.MaxChanges + 1)])).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.TooManyChanges);
        (await CheckAsync((WhatIfChangeRequest?)null)).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangeInvalid);
        (await CheckAsync(Leave(weeks: 1m) with { Kind = "teleport" })).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangeInvalid);
        (await CheckAsync(Leave())).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.LeaveNeedsWeeksOrHours);
        (await CheckAsync(Leave(weeks: 1m, hours: 8m))).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.LeaveNeedsWeeksOrHours);
        (await CheckAsync(Placeholder(new string('x', WhatIfLimits.MaxPlaceholderLabelLength + 1), 40m, new WhatIfPlaceholderSkillRequest("A", 3))))
            .Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangeInvalid);
    }

    [Fact]
    public async Task A_placeholder_with_the_ID_of_a_plan_member_whose_team_member_was_deleted_is_rejected()
    {
        _fixture.Team = [];
        WhatIfChangeRequest placeholder = Placeholder("Angular dev", 40m, new WhatIfPlaceholderSkillRequest("Angular", 4)) with { MemberId = Rahul };

        WhatIfPreviewResponse preview = await CheckOk(placeholder);

        preview.CanApply.ShouldBeFalse();
        preview.Changes.ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.AlreadyOnPlan));
    }

    [Fact]
    public async Task A_placeholder_without_an_ID_gets_a_new_version_7_one()
    {
        WhatIfChangeRequest placeholder = Placeholder("Angular dev", 40m, new WhatIfPlaceholderSkillRequest("Angular", 4)) with { MemberId = null };

        WhatIfPreviewResponse preview = await CheckOk(placeholder);

        Guid id = preview.Changes.ShouldHaveSingleItem().Request.MemberId.ShouldNotBeNull();
        id.Version.ShouldBe(7);
    }

    [Theory]
    [InlineData("weeks", 53)]
    [InlineData("weeks", -1)]
    [InlineData("hours", 8737)]
    [InlineData("hours", -1)]
    [InlineData("capacity", 169)]
    [InlineData("capacity", -1)]
    public async Task Leave_and_capacity_values_outside_their_bounds_are_a_validation_error(string field, int value)
    {
        WhatIfChangeRequest change = field switch
        {
            "weeks" => Leave(weeks: value),
            "hours" => Leave(hours: value),
            _ => Capacity(value),
        };

        (await CheckAsync(change)).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangeInvalid);
    }

    [Fact]
    public async Task A_leave_of_a_number_too_big_for_a_decimal_calculation_is_a_validation_error_not_a_crash()
    {
        (await CheckAsync(Leave(weeks: decimal.MaxValue))).Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangeInvalid);
    }

    [Fact]
    public async Task Leave_and_capacity_values_exactly_at_their_bounds_are_checked_by_the_plan_rules_not_refused_as_invalid()
    {
        (await CheckAsync(Leave(weeks: WhatIfLimits.MaxLeaveWeeks))).IsSuccess.ShouldBeTrue();
        (await CheckAsync(Leave(hours: WhatIfLimits.MaxLeaveHours))).IsSuccess.ShouldBeTrue();
        (await CheckAsync(Capacity(WhatIfLimits.MaxWeeklyHours))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Two_open_questions_are_answered_one_at_a_time_and_the_other_stays_a_question()
    {
        TeamMember rahulIyer = MemberBuilder.Valid("Rahul Iyer");
        TeamMember priyaNair = MemberBuilder.Valid("Priya Nair");
        _fixture.Team = [rahulIyer, MemberBuilder.Valid("Rahul Shah"), priyaNair, MemberBuilder.Valid("Priya Rao")];
        _fixture.ParserReads(Add("Rahul"), Add("Priya"));
        WhatIfChangeRequest[] asked = [.. (await _fixture.ParseAsync("Add Rahul and Priya")).Value.Changes.Select(change => change.Request)];

        WhatIfPreviewResponse afterFirst = await CheckOk(asked[0] with { MemberId = rahulIyer.Id.Value }, asked[1]);
        WhatIfPreviewResponse afterSecond = await CheckOk(afterFirst.Changes[0].Request, afterFirst.Changes[1].Request with { MemberId = priyaNair.Id.Value });

        afterFirst.CanApply.ShouldBeFalse();
        afterFirst.Changes.Select(change => change.Status).ShouldBe([WhatIfChangeStatuses.Ready, WhatIfChangeStatuses.NeedsChoice]);
        WhatIfQuestionResponse question = afterFirst.Questions.ShouldHaveSingleItem();
        (question.ChangeIndex, question.MentionedName).ShouldBe((1, "Priya"));
        question.Options.Select(option => option.Name).ShouldBe(["Priya Nair", "Priya Rao"], ignoreOrder: true);
        afterSecond.CanApply.ShouldBeTrue();
        afterSecond.Questions.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_person_and_an_unknown_task_stay_rejected_for_what_they_are_after_a_check()
    {
        _fixture.ParserReads(
            new ParsedWhatIfChange("leave", "Sunita", 1m, null, null, null, null, null),
            new ParsedWhatIfChange("pin", "Rahul", null, null, null, "T99", "the login screen", null));
        WhatIfChangeRequest[] asked = [.. (await _fixture.ParseAsync("Sunita is away, give the login screen to Rahul")).Value.Changes.Select(change => change.Request)];

        WhatIfPreviewResponse preview = await CheckOk(asked);

        preview.Changes.Select(change => change.RejectionReason).ShouldBe(
            [nameof(WhatIfRejectionReason.UnknownPerson), nameof(WhatIfRejectionReason.UnknownTask)]);
        preview.Changes.Select(change => (change.MentionedName, change.TaskMention)).ShouldBe([("Sunita", null), ("Rahul", "the login screen")]);
    }

    private static ParsedWhatIfChange Add(string person) => new("addPerson", person, null, null, null, null, null, null);

    private async Task<WhatIfPreviewResponse> CheckOk(params WhatIfChangeRequest[] changes)
    {
        Result<WhatIfPreviewResponse> result = await CheckAsync(changes);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private Task<Result<WhatIfPreviewResponse>> CheckAsync(params WhatIfChangeRequest?[]? changes) => _fixture.Check.HandleAsync(
        new CheckWhatIfCommand(_fixture.ProjectId, _fixture.VersionId, changes), WhatIfFixture.Token);

    private WhatIfChangeRequest Leave(decimal? weeks = null, decimal? hours = null, Guid? member = null) =>
        new(WhatIfChangeKinds.Leave, member ?? Rahul, weeks, hours, null, null, null, null);

    private WhatIfChangeRequest Capacity(decimal hours) =>
        new(WhatIfChangeKinds.WeeklyCapacity, Rahul, null, null, hours, null, null, null);

    private static WhatIfChangeRequest Member(string kind, Guid member) => new(kind, member, null, null, null, null, null, null);

    private static WhatIfChangeRequest Pin(string taskId, Guid member) =>
        new(WhatIfChangeKinds.Pin, member, null, null, null, taskId, null, null);

    private static WhatIfChangeRequest Placeholder(string label, decimal hours, params WhatIfPlaceholderSkillRequest[] skills) =>
        new(WhatIfChangeKinds.AddPlaceholder, Guid.NewGuid(), null, null, hours, null, label, skills);
}

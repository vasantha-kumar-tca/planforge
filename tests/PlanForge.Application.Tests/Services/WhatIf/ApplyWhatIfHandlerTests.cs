using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Application.Services.WhatIf;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.WhatIf;

public sealed class ApplyWhatIfHandlerTests
{
    private readonly WhatIfFixture _fixture = new();
    private Guid Rahul => _fixture.Rahul.Id.Value;

    [Fact]
    public async Task Applying_leave_saves_the_next_version_with_the_change_and_less_available_time()
    {
        _fixture.AllocatorGives(20m);

        Result<WhatIfApplyResponse> result = await ApplyAsync(Leave(weeks: 2m));

        PlanVersionResponse version = result.Value.Version.ShouldNotBeNull();
        result.Value.Rejected.ShouldBeNull();
        version.Number.ShouldBe(2);
        version.Origin.ShouldBe(PlanVersionOrigin.WhatIf);
        version.BasedOnVersionNumber.ShouldBe(1);
        await _fixture.Plans.Received(1).TryAddAsync(
            Arg.Is<PlanVersion>(created => created.Number == 2 && created.WhatIfChanges.Count == 1 && created.WhatIfChanges[0].LeaveHours == 80m),
            Arg.Is<PlanContent>(content => content.Pool.Members.Single().LeaveHours == 80m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_placeholder_is_saved_in_the_plan_and_never_in_the_resource_pool()
    {
        Result<WhatIfApplyResponse> result = await ApplyAsync(
            new WhatIfChangeRequest(
                WhatIfChangeKinds.AddPlaceholder, Guid.NewGuid(), null, null, 40m, null, "Senior Angular dev", [new WhatIfPlaceholderSkillRequest("Angular", 4)]));

        PlanPlaceholderResponse placeholder = result.Value.Version.ShouldNotBeNull().Placeholders.ShouldHaveSingleItem();
        placeholder.Label.ShouldBe("Senior Angular dev");
        placeholder.WeeklyCapacity.ShouldBe(40m);
        await _fixture.Plans.Received(1).TryAddAsync(
            Arg.Any<PlanVersion>(),
            Arg.Is<PlanContent>(content => content.Pool.Members.Count == 2 && content.Placeholders.Count == 1),
            Arg.Any<CancellationToken>());
        _fixture.Team.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Adding_a_pool_person_and_pinning_a_task_to_them_in_one_message_is_ready_and_assigns_the_task_to_them()
    {
        TeamMember priya = MemberBuilder.Valid("Priya Nair");
        _fixture.Team = [_fixture.Rahul, priya];
        _fixture.ParserReads(
            new ParsedWhatIfChange("addPerson", "Priya Nair", null, null, null, null, null, null),
            new ParsedWhatIfChange("pin", "Priya Nair", null, null, null, "T2", "the login screen", null));
        PlanForge.Agents.Abstractions.Matching.MemberId priyaId = new(priya.Id.Value);
        AllocationResult current = _fixture.Stored.Content.Allocation;
        _fixture.Allocation = current with
        {
            Assignments = [.. current.Assignments, new Assignment("T2", priyaId, 10m)],
            Unassigned = [.. current.Unassigned.Where(task => task.TaskId != "T2")],
            Loads = [.. current.Loads, new MemberLoad(priyaId, PlanVersionBuilder.AvailableHours, 10m)],
        };

        WhatIfPreviewResponse preview = (await _fixture.ParseAsync("Add Priya and give her the login screen")).Value;
        Result<WhatIfApplyResponse> applied = await ApplyAsync([.. preview.Changes.Select(change => change.Request)]);

        preview.CanApply.ShouldBeTrue();
        preview.Changes.Select(change => change.Status).ShouldBe([WhatIfChangeStatuses.Ready, WhatIfChangeStatuses.Ready]);
        preview.Changes.ShouldAllBe(change => change.MemberId == priya.Id.Value);
        applied.Value.Rejected.ShouldBeNull();
        await _fixture.Plans.Received(1).TryAddAsync(
            Arg.Any<PlanVersion>(),
            Arg.Is<PlanContent>(content =>
                content.Pool.Members.Any(member => member.MemberId == priyaId)
                && content.Pins.Any(pin => pin.TaskId == "T2" && pin.MemberId == priyaId)
                && content.Allocation.Assignments.Any(assignment => assignment.TaskId == "T2" && assignment.MemberId == priyaId)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apply_checks_the_changes_again_and_returns_the_rejected_ones_without_saving()
    {
        Result<WhatIfApplyResponse> result = await ApplyAsync(Leave(weeks: 1m), Leave(weeks: 52m) with { MemberId = Guid.NewGuid() });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBeNull();
        WhatIfChangeResponse rejected = result.Value.Rejected.ShouldNotBeNull().ShouldHaveSingleItem();
        rejected.RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.UnknownPerson));
        await _fixture.Plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_pin_the_allocator_cannot_keep_is_returned_as_rejected_and_nothing_is_saved()
    {
        _fixture.AllocatorGives(20m, new PlanForge.Agents.Abstractions.Planning.UnassignedTask("T2", PlanForge.Agents.Abstractions.Planning.UnassignedReason.PinnedMemberNotQualified));

        Result<WhatIfApplyResponse> result = await ApplyAsync(new WhatIfChangeRequest(WhatIfChangeKinds.Pin, Rahul, null, null, null, "T2", null, null));

        result.Value.Rejected.ShouldNotBeNull().ShouldHaveSingleItem().RejectionReason.ShouldBe(nameof(WhatIfRejectionReason.MemberNotQualified));
        await _fixture.Plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apply_on_a_version_that_is_not_the_latest_is_refused_as_a_stale_preview()
    {
        _fixture.Plans.NextNumberAsync(_fixture.Stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(3);

        Result<WhatIfApplyResponse> result = await ApplyAsync(Leave(weeks: 1m));

        result.Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.PreviewStale);
        await _fixture.Plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_running_run_refuses_the_apply_and_saves_nothing()
    {
        _fixture.Runs.HasRunningRunAsync(_fixture.Stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<WhatIfApplyResponse> result = await ApplyAsync(Leave(weeks: 1m));

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanVersionErrors.RunInProgress);
        await _fixture.Plans.DidNotReceive().TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_new_version_saved_by_someone_else_during_apply_is_reported_as_a_stale_preview()
    {
        _fixture.Plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(false);

        Result<WhatIfApplyResponse> result = await ApplyAsync(Leave(weeks: 1m));

        result.Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.PreviewStale);
    }

    [Fact]
    public async Task Apply_with_no_changes_or_an_unknown_project_fails_without_loading_anything_else()
    {
        (await _fixture.Apply.HandleAsync(
            new ApplyWhatIfCommand(_fixture.ProjectId, _fixture.VersionId, [], PlanFilterRequest.None), WhatIfFixture.Token))
            .Errors.ShouldHaveSingleItem().ShouldBe(WhatIfErrors.ChangesRequired);
        (await _fixture.Apply.HandleAsync(
            new ApplyWhatIfCommand(Guid.NewGuid(), _fixture.VersionId, [Leave(weeks: 1m)], PlanFilterRequest.None), WhatIfFixture.Token))
            .IsFailure.ShouldBeTrue();
    }

    private Task<Result<WhatIfApplyResponse>> ApplyAsync(params WhatIfChangeRequest[] changes) => _fixture.Apply.HandleAsync(
        new ApplyWhatIfCommand(_fixture.ProjectId, _fixture.VersionId, changes, PlanFilterRequest.None), WhatIfFixture.Token);

    private WhatIfChangeRequest Leave(decimal? weeks = null) =>
        new(WhatIfChangeKinds.Leave, Rahul, weeks, null, null, null, null, null);
}

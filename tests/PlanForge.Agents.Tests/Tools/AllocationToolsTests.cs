using System.Text.Json;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Allocation;
using PlanForge.Agents.Tools;
using static PlanForge.Agents.Tests.TestData.AllocationBuilder;

namespace PlanForge.Agents.Tests.Tools;

public sealed class AllocationToolsTests
{
    private static readonly PlanAllocator _allocator = new();
    private static readonly AllocationSuggestionChecker _checker = new(_allocator);

    private static readonly AllocationRequest _input = new(
        [Task("T1", "X", 30m), Task("T2", "X", 30m), Task("T3", "X", 10m)],
        Pool(Person(1, 40m, "X"), Person(2, 40m, "X")),
        Policy,
        Weeks,
        []);

    private static readonly AllocationResult _current = _allocator.Allocate(_input);

    private static string Member(int number) => Id(number).Value.ToString("D");

    private static object Check(params PinArgument[] pins) => CheckAllocationAdjustmentTool.Check(_checker, _input, _current, pins);

    private static ToolError Error(object result) => result.ShouldBeOfType<ToolError>();

    [Fact]
    public void A_pin_that_fits_is_reported_accepted_with_member_ids_as_text()
    {
        AdjustmentCheckResult result = Check(new PinArgument("T3", Member(2))).ShouldBeOfType<AdjustmentCheckResult>();

        result.Accepted.ShouldBeTrue();
        result.Reason.ShouldBeNull();
        result.HoursChanges.ShouldBe([new HoursChangeResult(Member(1), 40m, 30m), new HoursChangeResult(Member(2), 30m, 40m)]);
    }

    [Fact]
    public void A_task_that_changes_hands_is_reported_with_its_new_member()
    {
        AdjustmentCheckResult result = Check(new PinArgument("T1", Member(2))).ShouldBeOfType<AdjustmentCheckResult>();

        result.MovedTasks.ShouldBe([new MovedTaskResult("T2", Member(1))]);
    }

    [Fact]
    public void A_refused_pin_names_the_rejection_reason_and_the_task()
    {
        AdjustmentCheckResult result = Check(new PinArgument("T2", Member(2))).ShouldBeOfType<AdjustmentCheckResult>();

        result.Accepted.ShouldBeFalse();
        result.Reason.ShouldBe(nameof(RejectionReason.NoChange));
    }

    [Fact]
    public void An_unknown_task_is_a_refusal_not_an_error()
    {
        AdjustmentCheckResult result = Check(new PinArgument("T9", Member(2))).ShouldBeOfType<AdjustmentCheckResult>();

        result.Reason.ShouldBe(nameof(RejectionReason.UnknownTask));
        result.AffectedTaskId.ShouldBe("T9");
    }

    [Fact]
    public void An_unknown_member_is_a_refusal_not_an_error()
    {
        AdjustmentCheckResult result = Check(new PinArgument("T1", Member(7))).ShouldBeOfType<AdjustmentCheckResult>();

        result.Reason.ShouldBe(nameof(RejectionReason.UnknownMember));
    }

    [Fact]
    public void No_pins_is_an_error()
    {
        Error(CheckAllocationAdjustmentTool.Check(_checker, _input, _current, null)).Error.ShouldContain("at least one");
        Error(Check()).Error.ShouldContain("at least one");
    }

    [Fact]
    public void More_pins_than_the_limit_is_an_error()
    {
        PinArgument[] pins = [.. Enumerable.Range(1, AllocationReviewLimits.MaxPinsPerSuggestion + 1).Select(n => new PinArgument($"T{n}", Member(1)))];

        Error(Check(pins)).Error.ShouldContain(AllocationReviewLimits.MaxPinsPerSuggestion.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_blank_task_id_is_an_error(string taskId)
    {
        Error(Check(new PinArgument(taskId, Member(1)))).Error.ShouldContain("taskId");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Asha")]
    [InlineData("not-a-guid")]
    public void A_member_id_that_is_not_an_id_is_an_error(string memberId)
    {
        Error(Check(new PinArgument("T1", memberId))).Error.ShouldContain("memberId");
    }

    [Fact]
    public void Pinning_one_task_twice_is_an_error()
    {
        Error(Check(new PinArgument("T1", Member(1)), new PinArgument("T1", Member(2)))).Error.ShouldContain("only once");
    }

    [Fact]
    public void A_task_id_with_surrounding_spaces_is_checked_as_the_trimmed_task()
    {
        AdjustmentCheckResult result = Check(new PinArgument(" T3 ", Member(2))).ShouldBeOfType<AdjustmentCheckResult>();

        result.Reason.ShouldNotBe(nameof(RejectionReason.UnknownTask));
        result.Accepted.ShouldBeTrue();
    }

    [Fact]
    public void Pins_for_the_same_task_that_differ_only_in_spaces_are_duplicates()
    {
        Error(Check(new PinArgument("T3", Member(1)), new PinArgument(" T3", Member(2)))).Error.ShouldContain("only once");
    }

    [Fact]
    public async Task The_tool_is_named_for_the_model_and_returns_a_structured_result()
    {
        AIFunction tool = CheckAllocationAdjustmentTool.Create(_checker, _input, _current);
        string argument = $$"""{"pins":[{"taskId":"T3","memberId":"{{Member(2)}}"}]}""";

        object? result = await tool.InvokeAsync(
            new AIFunctionArguments(JsonSerializer.Deserialize<Dictionary<string, object?>>(argument)),
            TestContext.Current.CancellationToken);

        tool.Name.ShouldBe("check_allocation_adjustment");
        tool.Description.ShouldNotBeNullOrWhiteSpace();
        JsonSerializer.Serialize(result).ShouldContain("accepted");
    }
}

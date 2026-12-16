using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Services.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Plans;

public sealed class PlanFilterRequestValidatorTests
{
    [Fact]
    public void No_filter_is_valid_and_puts_every_task_in_scope()
    {
        Result<PlanBreakdownFilter> result = PlanFilterRequestValidator.Validate(PlanFilterRequest.None);

        result.Value.ShouldBe(PlanBreakdownFilter.None);
        result.Value.IsActive.ShouldBeFalse();
    }

    [Theory]
    [InlineData("assigned", PlanTaskStatus.Assigned)]
    [InlineData("UNASSIGNED", PlanTaskStatus.Unassigned)]
    [InlineData("skillGap", PlanTaskStatus.SkillGap)]
    [InlineData(" SkillGap ", PlanTaskStatus.SkillGap)]
    public void The_status_is_read_by_name_ignoring_case(string status, PlanTaskStatus expected)
    {
        Result<PlanBreakdownFilter> result = PlanFilterRequestValidator.Validate(new PlanFilterRequest(null, null, null, status));

        result.Value.Status.ShouldBe(expected);
    }

    [Theory]
    [InlineData("Done")]
    [InlineData("1")]
    [InlineData("Assigned,SkillGap")]
    public void An_unknown_status_is_a_validation_error_on_status(string status)
    {
        Result<PlanBreakdownFilter> result = PlanFilterRequestValidator.Validate(new PlanFilterRequest(null, null, null, status));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Plans.UnknownTaskStatus");
        error.Type.ShouldBe(ErrorType.Validation);
        error.Target.ShouldBe(PlanVersionErrors.FilterStatusProperty);
    }

    [Fact]
    public void Text_and_layer_are_trimmed_and_blank_ones_are_not_set()
    {
        Guid assignee = Guid.NewGuid();

        PlanBreakdownFilter trimmed = PlanFilterRequestValidator.Validate(new PlanFilterRequest("  invoice ", assignee, " Backend ", " ")).Value;
        PlanBreakdownFilter blank = PlanFilterRequestValidator.Validate(new PlanFilterRequest("   ", null, "", null)).Value;

        trimmed.ShouldBe(new PlanBreakdownFilter("invoice", assignee, "Backend", null));
        blank.ShouldBe(PlanBreakdownFilter.None);
    }

    [Fact]
    public void Text_of_the_maximum_length_after_trimming_is_accepted()
    {
        string text = new('a', PlanFilterRequestValidator.MaxTextLength);

        Result<PlanBreakdownFilter> result = PlanFilterRequestValidator.Validate(new PlanFilterRequest($"  {text}  ", null, null, null));

        result.Value.Text.ShouldBe(text);
    }

    [Fact]
    public void Text_one_character_over_the_maximum_is_a_validation_error_on_q()
    {
        string text = new('a', PlanFilterRequestValidator.MaxTextLength + 1);

        Result<PlanBreakdownFilter> result = PlanFilterRequestValidator.Validate(new PlanFilterRequest(text, null, null, null));

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Plans.FilterTextTooLong");
        error.Target.ShouldBe(PlanVersionErrors.FilterTextProperty);
    }

    [Fact]
    public void Every_invalid_value_is_reported_together()
    {
        string text = new('a', PlanFilterRequestValidator.MaxTextLength + 1);

        Result<PlanBreakdownFilter> result = PlanFilterRequestValidator.Validate(new PlanFilterRequest(text, null, null, "Done"));

        result.Errors.Select(error => error.Target).ShouldBe([PlanVersionErrors.FilterTextProperty, PlanVersionErrors.FilterStatusProperty]);
    }
}

using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.Tests.Projects;

public sealed class ProjectDetailsTests
{
    [Fact]
    public void A_valid_name_and_duration_give_details()
    {
        Result<ProjectDetails> result = ProjectDetails.Create("Billing rewrite", 12);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Billing rewrite");
        result.Value.DurationWeeks.ShouldBe(12);
    }

    [Fact]
    public void The_name_is_trimmed()
    {
        ProjectDetails.Create("  Billing  ", 4).Value.Name.ShouldBe("Billing");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_name_is_required(string? name)
    {
        Result<ProjectDetails> result = ProjectDetails.Create(name, 4);

        result.Errors.ShouldBe([ProjectErrors.NameRequired]);
    }

    [Fact]
    public void A_name_of_exactly_the_maximum_length_is_accepted()
    {
        ProjectDetails.Create(new string('a', ProjectLimits.MaxNameLength), 4).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_name_one_over_the_maximum_length_is_too_long()
    {
        Result<ProjectDetails> result = ProjectDetails.Create(new string('a', ProjectLimits.MaxNameLength + 1), 4);

        result.Errors.ShouldBe([ProjectErrors.NameTooLong]);
    }

    [Fact]
    public void Spaces_around_a_name_of_the_maximum_length_do_not_count()
    {
        ProjectDetails.Create($"  {new string('a', ProjectLimits.MaxNameLength)}  ", 4).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(52)]
    [InlineData(104)]
    public void A_duration_from_1_to_104_weeks_is_accepted(int weeks)
    {
        ProjectDetails.Create("Billing", weeks).Value.DurationWeeks.ShouldBe(weeks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(105)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void A_duration_outside_1_to_104_weeks_is_out_of_range(int weeks)
    {
        Result<ProjectDetails> result = ProjectDetails.Create("Billing", weeks);

        result.Errors.ShouldBe([ProjectErrors.DurationWeeksOutOfRange]);
    }

    [Fact]
    public void A_missing_duration_is_required()
    {
        Result<ProjectDetails> result = ProjectDetails.Create("Billing", null);

        result.Errors.ShouldBe([ProjectErrors.DurationWeeksRequired]);
    }

    [Fact]
    public void Every_violation_is_reported_at_once()
    {
        Result<ProjectDetails> result = ProjectDetails.Create(" ", 0);

        result.Errors.Select(error => error.Target).ShouldBe(["Name", "DurationWeeks"]);
    }

    [Fact]
    public void Failed_details_have_no_value()
    {
        Result<ProjectDetails> result = ProjectDetails.Create(null, null);

        Should.Throw<InvalidOperationException>(() => result.Value);
    }
}

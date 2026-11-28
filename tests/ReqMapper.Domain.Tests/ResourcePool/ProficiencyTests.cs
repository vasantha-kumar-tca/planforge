using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class ProficiencyTests
{
    [Fact]
    public void The_scale_runs_from_1_to_5()
    {
        Proficiency.Minimum.ShouldBe(1);
        Proficiency.Maximum.ShouldBe(5);
    }

    [Theory]
    [InlineData(Proficiency.Minimum)]
    [InlineData(3)]
    [InlineData(Proficiency.Maximum)]
    public void A_value_on_the_scale_is_accepted(int value)
    {
        Result<Proficiency> result = Proficiency.Create(value);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(Proficiency.Minimum - 1)]
    [InlineData(Proficiency.Maximum + 1)]
    [InlineData(int.MaxValue)]
    public void A_value_outside_the_scale_is_rejected(int value)
    {
        Result<Proficiency> result = Proficiency.Create(value);

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.ProficiencyOutOfRange);
    }

    [Fact]
    public void The_error_message_is_built_from_the_scale_constants()
    {
        ResourcePoolErrors.ProficiencyOutOfRange.Message
            .ShouldBe($"Proficiency must be from {Proficiency.Minimum} to {Proficiency.Maximum}.");
        ResourcePoolErrors.ProficiencyOutOfRange.Message.ShouldBe("Proficiency must be from 1 to 5.");
    }
}

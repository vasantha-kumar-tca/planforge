using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.Tests.TestData;

namespace ReqMapper.Domain.Tests.ResourcePool;

public sealed class YearsOfExperienceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(50)]
    public void Years_from_zero_to_the_maximum_are_accepted(int years)
    {
        YearsOfExperience.Create(years, TestPolicy.Experience).Value.Value.ShouldBe(years);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public void Years_outside_the_range_are_rejected_with_the_range_message(int years)
    {
        Result<YearsOfExperience> result = YearsOfExperience.Create(years, TestPolicy.Experience);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("ResourcePool.YearsOfExperienceOutOfRange");
        error.Target.ShouldBe("YearsOfExperience");
        error.Message.ShouldBe("Years of experience must be a whole number from 0 to 50.");
    }

    [Fact]
    public void A_null_policy_is_a_programmer_error()
    {
        Should.Throw<ArgumentNullException>(() => YearsOfExperience.Create(1, null!));
    }
}

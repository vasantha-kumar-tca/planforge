using ReqMapper.Application.Helpers.Plans;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanKeyComparerTests
{
    [Fact]
    public void Story_keys_sort_by_their_numbers()
    {
        string[] keys = ["S1.10", "S2.1", "S1.2", "S1.1"];

        keys.Order(PlanKeyComparer.Instance).ShouldBe(["S1.1", "S1.2", "S1.10", "S2.1"]);
    }

    [Fact]
    public void Task_keys_sort_by_their_numbers()
    {
        string[] keys = ["T10", "T9", "T1"];

        keys.Order(PlanKeyComparer.Instance).ShouldBe(["T1", "T9", "T10"]);
    }

    [Fact]
    public void Equal_keys_compare_as_equal()
    {
        PlanKeyComparer.Instance.Compare("E3", "E3").ShouldBe(0);
    }
}

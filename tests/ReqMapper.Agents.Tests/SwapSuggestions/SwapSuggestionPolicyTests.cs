using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Agents.Agents.SwapSuggester;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Tests.TestData;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.SwapSuggestions;

public sealed class SwapSuggestionPolicyTests
{
    private const string Current = "Java";

    private static readonly PoolSkillIndex _pool = new(
        PoolBuilder.DemoTeam.Snapshot,
        [PoolBuilder.DemoTeam.DotNetFamily],
        new UpperCaseSkillNameNormaliser());

    private static SwapProposalItem Item(string technology, string skill = "Python", string reason = "It fits.") => new(technology, skill, reason);

    private static SwapPolicyResult Apply(params SwapProposalItem[] items) => SwapSuggestionPolicy.Apply(new SwapProposal(items), Current, _pool);

    [Fact]
    public void Every_field_is_trimmed()
    {
        SwapPolicyResult result = Apply(Item("  Go  ", "  Python ", "  Small and fast.  "));

        SuggestedSwap kept = result.Kept.ShouldHaveSingleItem();
        kept.Technology.ShouldBe("Go");
        kept.SkillName.ShouldBe("Python");
        kept.Reason.ShouldBe("Small and fast.");
    }

    [Theory]
    [InlineData("", "Python", "Reason")]
    [InlineData("   ", "Python", "Reason")]
    [InlineData("Go", "", "Reason")]
    [InlineData("Go", "Python", "  ")]
    public void An_item_with_an_empty_field_is_dropped(string technology, string skill, string reason)
    {
        SwapPolicyResult result = Apply(Item(technology, skill, reason));

        result.Kept.ShouldBeEmpty();
        result.DroppedCount.ShouldBe(1);
    }

    [Fact]
    public void Names_and_reasons_are_kept_at_their_limit_and_dropped_over_it()
    {
        string atLimit = new('a', SwapSuggestionLimits.MaxNameLength);
        string overLimit = new('b', SwapSuggestionLimits.MaxNameLength + 1);
        string reasonAtLimit = new('r', SwapSuggestionLimits.MaxReasonLength);
        string reasonOverLimit = new('r', SwapSuggestionLimits.MaxReasonLength + 1);

        SwapPolicyResult result = Apply(
            Item(atLimit, atLimit, reasonAtLimit),
            Item(overLimit),
            Item("Rust", overLimit),
            Item("Elixir", "Python", reasonOverLimit));

        result.Kept.ShouldHaveSingleItem().Technology.ShouldBe(atLimit);
        result.DroppedCount.ShouldBe(3);
    }

    [Theory]
    [InlineData("Java")]
    [InlineData("java")]
    [InlineData("  JAVA ")]
    public void The_current_technology_is_dropped_whatever_its_case(string technology)
    {
        SwapPolicyResult result = Apply(Item(technology), Item("Go"));

        result.Kept.ShouldHaveSingleItem().Technology.ShouldBe("Go");
    }

    [Fact]
    public void A_duplicate_technology_is_dropped_and_the_first_is_kept()
    {
        SwapPolicyResult result = Apply(Item("Go", "Python", "First."), Item("GO", "Rust", "Second."));

        result.Kept.ShouldHaveSingleItem().Reason.ShouldBe("First.");
        result.DroppedCount.ShouldBe(1);
    }

    [Fact]
    public void At_most_three_suggestions_are_kept_in_the_order_given()
    {
        SwapPolicyResult result = Apply(Item("Go"), Item("Rust"), Item("Kotlin"), Item("Elixir"), Item("Scala"));

        result.Kept.Select(item => item.Technology).ShouldBe(["Go", "Rust", "Kotlin"]);
        result.DroppedCount.ShouldBe(2);
    }

    [Fact]
    public void Dropped_items_do_not_use_up_the_limit()
    {
        SwapPolicyResult result = Apply(Item(""), Item("Java"), Item("Go"), Item("Rust"), Item("Kotlin"));

        result.Kept.Select(item => item.Technology).ShouldBe(["Go", "Rust", "Kotlin"]);
    }

    [Fact]
    public void A_null_item_or_a_null_field_is_dropped_instead_of_thrown_on()
    {
        SwapProposal proposal = new([null!, new SwapProposalItem("Go", null!, "Reason"), Item("Rust")]);

        SwapPolicyResult result = SwapSuggestionPolicy.Apply(proposal, Current, _pool);

        result.Kept.ShouldHaveSingleItem().Technology.ShouldBe("Rust");
        result.DroppedCount.ShouldBe(2);
    }

    [Fact]
    public void When_every_item_is_dropped_the_result_is_empty()
    {
        SwapPolicyResult result = Apply(Item("Java"), Item(""));

        result.Kept.ShouldBeEmpty();
        result.DroppedCount.ShouldBe(2);
    }

    [Fact]
    public void The_holder_count_comes_from_the_pool_and_counts_confirmed_aliases()
    {
        SwapPolicyResult result = Apply(Item("Python stack", "python"), Item(".NET stack", ".net"), Item("Rust", "Rust"));

        result.Kept.Select(item => item.PoolHolderCount).ShouldBe([1, 3, 0]);
    }

    [Fact]
    public void A_skill_nobody_holds_has_a_count_of_zero_and_is_kept()
    {
        SwapPolicyResult result = Apply(Item("Kotlin", "Kotlin"));

        result.Kept.ShouldHaveSingleItem().PoolHolderCount.ShouldBe(0);
        result.DroppedCount.ShouldBe(0);
    }
}

using ReqMapper.Agents.Abstractions.BlueprintDiscussion;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.BlueprintAdvisor;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Tests.TestData;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.BlueprintDiscussion;

public sealed class BlueprintAdvicePolicyTests
{
    private const string Answer = "Kubernetes was chosen because the documents ask for it.";

    private static readonly PoolSkillIndex _pool = new(
        PoolBuilder.DemoTeam.Snapshot,
        [PoolBuilder.DemoTeam.DotNetFamily],
        new UpperCaseSkillNameNormaliser());

    private static readonly DiscussedChoice[] _choices =
    [
        Choice("Backend", "Java", OriginTag.Mandated),
        Choice("Hosting", "Kubernetes", OriginTag.Recommended),
        Choice("Database", "PostgreSQL", OriginTag.PoolAligned),
        Choice("Frontend", "Angular", OriginTag.PoolAligned),
        Choice("Testing", "xUnit", OriginTag.Preferred),
    ];

    private static DiscussedChoice Choice(string layer, string technology, OriginTag origin, PendingChoice? pending = null) =>
        new(layer, technology, technology, origin, PotentialGap: false, "Because.", [], pending);

    private static BlueprintAdviceProposalItem Item(string layer, string technology = "Azure Container Apps", string skill = "Azure", string reason = "It fits.") =>
        new(layer, technology, skill, reason);

    private static BlueprintAdvicePolicyResult Apply(string answer, IReadOnlyList<DiscussedChoice>? choices = null, params BlueprintAdviceProposalItem[] items) =>
        BlueprintAdvicePolicy.Apply(new BlueprintAdviceProposal(answer, items), choices ?? _choices, _pool);

    private static BlueprintAdvicePolicyResult Apply(params BlueprintAdviceProposalItem[] items) => Apply(Answer, null, items);

    [Fact]
    public void A_null_proposal_is_an_invalid_model_response()
    {
        BlueprintAdvicePolicyResult result = BlueprintAdvicePolicy.Apply(null, _choices, _pool);

        result.Advice.Outcome.ShouldBe(BlueprintAdviceOutcome.InvalidModelResponse);
        result.Advice.Changes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_answer_is_an_invalid_model_response(string answer)
    {
        Apply(answer, null, Item("Hosting")).Advice.Outcome.ShouldBe(BlueprintAdviceOutcome.InvalidModelResponse);
    }

    [Fact]
    public void An_answer_is_trimmed_and_kept_at_its_limit_but_invalid_over_it()
    {
        string atLimit = new('a', BlueprintAdviceLimits.MaxAnswerLength);

        BlueprintAdvice kept = Apply($"  {atLimit}  ").Advice;
        BlueprintAdvice rejected = Apply(atLimit + "a").Advice;

        kept.Outcome.ShouldBe(BlueprintAdviceOutcome.Completed);
        kept.Answer.ShouldBe(atLimit);
        rejected.Outcome.ShouldBe(BlueprintAdviceOutcome.InvalidModelResponse);
    }

    [Fact]
    public void A_valid_change_carries_the_current_technology_and_the_counts_C_sharp_computed()
    {
        BlueprintAdvicePolicyResult result = Apply(Item("hosting", "  Azure Container Apps ", " Azure ", " Fits. "));

        ProposedBlueprintChange change = result.Advice.Changes.ShouldHaveSingleItem();
        change.Layer.ShouldBe("Hosting");
        change.CurrentTechnology.ShouldBe("Kubernetes");
        change.Technology.ShouldBe("Azure Container Apps");
        change.SkillName.ShouldBe("Azure");
        change.Reason.ShouldBe("Fits.");
        change.PoolHolderCount.ShouldBe(1);
        change.OriginIfAccepted.ShouldBe(OriginTag.PoolAligned);
        change.PotentialGap.ShouldBeFalse();
    }

    [Fact]
    public void A_skill_nobody_holds_is_recommended_and_a_gap()
    {
        ProposedBlueprintChange change = Apply(Item("Hosting", "Nomad", "Nomad")).Advice.Changes.ShouldHaveSingleItem();

        change.PoolHolderCount.ShouldBe(0);
        change.OriginIfAccepted.ShouldBe(OriginTag.Recommended);
        change.PotentialGap.ShouldBeTrue();
    }

    [Fact]
    public void Holders_are_counted_through_a_confirmed_alias()
    {
        ProposedBlueprintChange change = Apply(Item("Hosting", "ASP.NET Core", "ASP.NET Core")).Advice.Changes.ShouldHaveSingleItem();

        change.PoolHolderCount.ShouldBe(3);
    }

    [Theory]
    [InlineData("", "Azure", "Reason")]
    [InlineData("Go", "  ", "Reason")]
    [InlineData("Go", "Azure", "")]
    public void A_change_with_an_empty_field_is_dropped(string technology, string skill, string reason)
    {
        Apply(Item("Hosting", technology, skill, reason)).Advice.Changes.ShouldBeEmpty();
    }

    [Fact]
    public void An_empty_layer_and_an_unknown_layer_are_dropped()
    {
        Apply(Item(""), Item("Messaging")).Advice.Changes.ShouldBeEmpty();
    }

    [Fact]
    public void Names_and_reasons_are_kept_at_their_limit_and_dropped_over_it()
    {
        string atLimit = new('a', BlueprintAdviceLimits.MaxNameLength);
        string overLimit = new('b', BlueprintAdviceLimits.MaxNameLength + 1);
        string reasonAtLimit = new('r', BlueprintAdviceLimits.MaxReasonLength);
        string reasonOverLimit = new('r', BlueprintAdviceLimits.MaxReasonLength + 1);

        BlueprintAdvicePolicyResult result = Apply(
            Item("Hosting", atLimit, atLimit, reasonAtLimit),
            Item("Database", overLimit),
            Item("Frontend", "Vue", overLimit),
            Item("Testing", "NUnit", "NUnit", reasonOverLimit));

        result.Advice.Changes.ShouldHaveSingleItem().Technology.ShouldBe(atLimit);
    }

    [Fact]
    public void A_change_to_the_current_technology_is_dropped_whatever_the_case()
    {
        Apply(Item("Hosting", "kubernetes", "Kubernetes")).Advice.Changes.ShouldBeEmpty();
    }

    [Fact]
    public void The_pending_swap_is_the_current_technology()
    {
        DiscussedChoice[] choices = [Choice("Hosting", "Kubernetes", OriginTag.Recommended, new PendingChoice("Nomad", "Nomad"))];

        BlueprintAdvicePolicyResult same = Apply(Answer, choices, Item("Hosting", "Nomad", "Nomad"));
        BlueprintAdvicePolicyResult other = Apply(Answer, choices, Item("Hosting", "Azure Container Apps"));

        same.Advice.Changes.ShouldBeEmpty();
        other.Advice.Changes.ShouldHaveSingleItem().CurrentTechnology.ShouldBe("Nomad");
    }

    [Fact]
    public void Reverting_a_pending_swap_to_the_proposed_technology_is_allowed()
    {
        DiscussedChoice[] choices = [Choice("Hosting", "Kubernetes", OriginTag.Recommended, new PendingChoice("Nomad", "Nomad"))];

        BlueprintAdvicePolicyResult result = Apply(Answer, choices, Item("Hosting", "Kubernetes", "Kubernetes"));

        result.Advice.Changes.ShouldHaveSingleItem().CurrentTechnology.ShouldBe("Nomad");
    }

    [Fact]
    public void A_second_change_for_the_same_layer_is_dropped()
    {
        BlueprintAdvicePolicyResult result = Apply(Item("Hosting", "Nomad", "Nomad"), Item("HOSTING", "Azure Container Apps"));

        result.Advice.Changes.ShouldHaveSingleItem().Technology.ShouldBe("Nomad");
    }

    [Fact]
    public void A_change_to_a_mandated_layer_is_dropped_and_the_layer_named_once()
    {
        BlueprintAdvicePolicyResult result = Apply(Item("backend", "Go", "Go"), Item("Backend", "Rust", "Rust"), Item("Hosting", "Nomad", "Nomad"));

        result.Advice.Changes.ShouldHaveSingleItem().Layer.ShouldBe("Hosting");
        result.Advice.MandatedLayersLeftOut.ShouldBe(["Backend"]);
    }

    [Fact]
    public void A_mandated_layer_proposed_with_its_own_technology_is_not_named_as_left_out()
    {
        BlueprintAdvicePolicyResult result = Apply(Item("Backend", "Java", "Java"));

        result.Advice.MandatedLayersLeftOut.ShouldBeEmpty();
    }

    [Fact]
    public void Five_valid_changes_become_three()
    {
        BlueprintAdvicePolicyResult result = Apply(
            Item("Hosting", "A", "A"),
            Item("Database", "B", "B"),
            Item("Frontend", "C", "C"),
            Item("Testing", "D", "D"),
            Item("Backend", "E", "E"));

        result.Advice.Changes.Select(change => change.Layer).ShouldBe(["Hosting", "Database", "Frontend"]);
        result.DroppedCount.ShouldBe(1);
    }

    [Fact]
    public void A_null_item_or_a_null_field_is_dropped()
    {
        BlueprintAdviceProposalItem?[] items = [null, new BlueprintAdviceProposalItem("Hosting", null!, "Azure", "Reason"), Item("Database", "MySQL", "MySQL")];

        BlueprintAdvicePolicyResult result = BlueprintAdvicePolicy.Apply(new BlueprintAdviceProposal(Answer, items!), _choices, _pool);

        result.Advice.Changes.ShouldHaveSingleItem().Layer.ShouldBe("Database");
    }
}

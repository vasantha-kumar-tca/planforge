using System.Text.Json;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Tests.TestData;
using PlanForge.Agents.Tests.TestDoubles;
using PlanForge.Agents.Tools;

namespace PlanForge.Agents.Tests.Tools;

public sealed class PoolToolsTests
{
    private static readonly PoolSkillIndex _pool = new(
        PoolBuilder.DemoTeam.Snapshot, [PoolBuilder.DemoTeam.DotNetFamily], new UpperCaseSkillNameNormaliser());

    [Fact]
    public void Counting_a_skill_returns_its_key_and_holders()
    {
        CountSkillHoldersTool.Count(_pool, "Angular", null).ShouldBe(new SkillHolderResult("ANGULAR", 1, false));
    }

    [Fact]
    public void A_confirmed_alias_adds_holders_and_says_so()
    {
        SkillHolderResult result = CountSkillHoldersTool.Count(_pool, ".NET", null).ShouldBeOfType<SkillHolderResult>();

        result.HolderCount.ShouldBe(3);
        result.MatchedThroughAlias.ShouldBeTrue();
    }

    [Fact]
    public void A_minimum_proficiency_leaves_out_weaker_members()
    {
        CountSkillHoldersTool.Count(_pool, "C#", 4).ShouldBeOfType<SkillHolderResult>().HolderCount.ShouldBe(2);
    }

    [Fact]
    public void A_skill_nobody_holds_counts_zero()
    {
        CountSkillHoldersTool.Count(_pool, "Cobol", null).ShouldBeOfType<SkillHolderResult>().HolderCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData("Azure", 0)]
    [InlineData("Azure", 6)]
    public void An_unusable_argument_returns_an_error_result_and_never_throws(string? skill, int? proficiency)
    {
        CountSkillHoldersTool.Count(_pool, skill, proficiency).ShouldBeOfType<ToolError>().Error.ShouldNotBeEmpty();
    }

    [Fact]
    public void A_skill_name_over_one_hundred_characters_returns_an_error()
    {
        CountSkillHoldersTool.Count(_pool, new string('a', 101), null).ShouldBeOfType<ToolError>();
    }

    [Fact]
    public async Task The_function_the_model_calls_returns_the_count_as_json()
    {
        AIFunction function = CountSkillHoldersTool.Create(_pool);

        object? result = await function.InvokeAsync(new AIFunctionArguments { ["skillName"] = "Azure" }, TestContext.Current.CancellationToken);

        function.Name.ShouldBe(CountSkillHoldersTool.Name);
        JsonSerializer.Serialize(result).ShouldContain("\"HolderCount\":1");
    }

    [Fact]
    public async Task Listing_the_pool_returns_every_skill_with_its_holders()
    {
        AIFunction function = ListPoolSkillsTool.Create(_pool);

        object? result = await function.InvokeAsync(new AIFunctionArguments(), TestContext.Current.CancellationToken);

        function.Name.ShouldBe(ListPoolSkillsTool.Name);
        string json = JsonSerializer.Serialize(result);
        json.ShouldContain("Angular");
        json.ShouldContain("PostgreSQL");
    }
}

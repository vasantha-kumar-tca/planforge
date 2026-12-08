using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Tests.TestData;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.ExternalTools;

/// <summary>The agents that may use external tools see members by id only (ADR 0015), so a search query can never carry a person's name out.</summary>
public sealed class MemberNamesStayOutTests
{
    [Fact]
    public void The_contract_records_the_two_agents_read_have_no_member_name_property()
    {
        Type[] contracts =
        [
            typeof(PoolMemberSkills),
            typeof(PoolSkillSnapshot),
            typeof(RiskReviewRequest),
            typeof(RiskFindings),
            typeof(UpskillCandidate),
            typeof(UnassignableTaskFinding),
            typeof(OverloadFinding),
            typeof(BusFactorFinding),
            typeof(BottleneckFinding),
        ];

        string[] nameProperties =
        [
            .. contracts.SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                .Where(property => property.Name.Contains("MemberName", StringComparison.Ordinal) || property.Name is "DisplayName" or "FullName" or "Name")
                .Select(property => $"{property.DeclaringType?.Name}.{property.Name}"),
        ];

        nameProperties.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_reviewer_message_names_members_by_id_only()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying("""{"narratives":[]}""");
        using ServiceProvider provider = AgentServices.Build(client);

        await provider.GetRequiredService<IRiskReviewer>().ReviewAsync(RiskBuilder.DemoPlan.Request, textSink: null, callSink: null, TestContext.Current.CancellationToken);

        string user = client.Requests.ShouldHaveSingleItem().UserTexts.ShouldHaveSingleItem();
        foreach (string name in new[] { "Rahul", "Tomas", "Priya", "Sofia", "Mei" })
        {
            user.ShouldNotContain(name);
        }

        user.ShouldContain("memberId");
    }
}

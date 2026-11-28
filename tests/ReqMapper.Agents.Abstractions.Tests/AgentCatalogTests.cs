using System.Reflection;

namespace ReqMapper.Agents.Abstractions.Tests;

public sealed class AgentCatalogTests
{
    private static readonly string[] _agentsThatRequireToolCalling =
    [
        AgentNames.SolutionArchitect,
        AgentNames.TaskDecomposer,
        AgentNames.ResourceMatcher,
    ];

    private static readonly string[] _agentsThatAcceptExternalTools =
    [
        AgentNames.SolutionArchitect,
        AgentNames.GapRiskReviewer,
    ];

    [Fact]
    public void Every_agent_name_has_exactly_one_descriptor()
    {
        IEnumerable<string> catalogNames = AgentCatalog.All.Select(descriptor => descriptor.Name);

        catalogNames.ShouldBe(AgentNameConstants(), ignoreOrder: true);
    }

    [Fact]
    public void Descriptor_names_are_unique()
    {
        string[] duplicates = [.. AgentCatalog.All
            .GroupBy(descriptor => descriptor.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        duplicates.ShouldBeEmpty();
    }

    [Fact]
    public void Only_the_solution_architect_task_decomposer_and_resource_matcher_require_tool_calling()
    {
        IEnumerable<string> names = AgentCatalog.All
            .Where(descriptor => descriptor.RequiresToolCalling)
            .Select(descriptor => descriptor.Name);

        names.ShouldBe(_agentsThatRequireToolCalling, ignoreOrder: true);
    }

    [Fact]
    public void Only_the_solution_architect_and_gap_risk_reviewer_accept_external_tools()
    {
        IEnumerable<string> names = AgentCatalog.All
            .Where(descriptor => descriptor.AcceptsExternalTools)
            .Select(descriptor => descriptor.Name);

        names.ShouldBe(_agentsThatAcceptExternalTools, ignoreOrder: true);
    }

    [Fact]
    public void The_requirements_analyst_gets_no_tools_of_any_kind()
    {
        AgentDescriptor analyst = AgentCatalog.All.Single(descriptor => descriptor.Name == AgentNames.RequirementsAnalyst);

        analyst.ShouldBe(new AgentDescriptor(AgentNames.RequirementsAnalyst, RequiresToolCalling: false, AcceptsExternalTools: false));
    }

    [Fact]
    public void The_catalog_is_read_only_even_when_cast_to_a_mutable_collection_interface()
    {
        IReadOnlyList<AgentDescriptor> all = AgentCatalog.All;

        all.ShouldNotBeOfType<AgentDescriptor[]>();
        all.ShouldBeAssignableTo<ICollection<AgentDescriptor>>().ShouldSatisfyAllConditions(
            collection => collection.IsReadOnly.ShouldBeTrue(),
            collection => Should.Throw<NotSupportedException>(() => collection.Clear()));
    }

    private static string[] AgentNameConstants() =>
    [
        .. typeof(AgentNames)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string?)field.GetRawConstantValue() ?? string.Empty),
    ];
}

using System.Text.Json;
using System.Text.Json.Serialization;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Abstractions.Tests;

/// <summary>Blueprints stored before diagrams have no context, kind or responsibility; they must still load.</summary>
public sealed class BlueprintContextJsonTests
{
    private static readonly JsonSerializerOptions _web = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private const string LegacyBlueprint = """
        {"choices":[{"layer":"Backend","technology":"ASP.NET Core","skillName":"C#","skillKey":"csharp","origin":"Mandated",
        "poolHolderCount":2,"potentialGap":false,"rationale":"Required.","evidence":[],"replaces":null}]}
        """;

    [Fact]
    public void A_blueprint_stored_without_context_reads_back_with_null_context()
    {
        TechBlueprint? blueprint = JsonSerializer.Deserialize<TechBlueprint>(LegacyBlueprint, _web);

        blueprint.ShouldNotBeNull().Context.ShouldBeNull();
    }

    [Fact]
    public void A_choice_stored_without_kind_or_responsibility_reads_back_with_the_defaults()
    {
        TechBlueprint? blueprint = JsonSerializer.Deserialize<TechBlueprint>(LegacyBlueprint, _web);

        TechChoice choice = blueprint.ShouldNotBeNull().Choices.ShouldHaveSingleItem();
        choice.Kind.ShouldBe(ContainerKind.Other);
        choice.Responsibility.ShouldBe("");
    }

    [Fact]
    public void A_context_stored_without_flows_reads_back_with_null_flows()
    {
        const string StoredBeforeFlows = """{"choices":[],"context":{"people":[],"externalSystems":[],"relationships":[]}}""";

        TechBlueprint? blueprint = JsonSerializer.Deserialize<TechBlueprint>(StoredBeforeFlows, _web);

        blueprint.ShouldNotBeNull().Context.ShouldNotBeNull().Flows.ShouldBeNull();
    }
}

using System.Reflection;

namespace ReqMapper.Agents.Abstractions.Tests;

public sealed class AgentNamesTests
{
    [Fact]
    public void There_are_eleven_agent_names()
    {
        FieldInfo[] constants = AgentNameFields();

        constants.Length.ShouldBe(11);
    }

    [Fact]
    public void Each_name_equals_its_constant_name_so_configuration_keys_read_like_the_code()
    {
        foreach (FieldInfo field in AgentNameFields())
        {
            field.GetRawConstantValue().ShouldBe(field.Name);
        }
    }

    private static FieldInfo[] AgentNameFields() =>
    [
        .. typeof(AgentNames)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string)),
    ];
}

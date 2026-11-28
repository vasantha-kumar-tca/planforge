using System.Reflection;

namespace ReqMapper.ArchitectureTests;

/// <summary>
/// Enforces the dependency direction described in docs/architecture.md.
/// Rules are allow-lists: an assembly may reference only the ReqMapper assemblies listed for it.
/// The compiler drops unused project references, so these rules check real usage.
/// </summary>
public sealed class DependencyRuleTests
{
    private const string ResultsNamespace = "ReqMapper.Domain.Results";

    public static TheoryData<string, string[]> AllowedReqMapperReferences => new()
    {
        { "ReqMapper.Agents.Abstractions", [] },
        { "ReqMapper.Agents", ["ReqMapper.Agents.Abstractions"] },
        { "ReqMapper.Agents.Presentation", ["ReqMapper.Agents.Abstractions"] },
        { "ReqMapper.Domain", [] },
        { "ReqMapper.Application", ["ReqMapper.Domain", "ReqMapper.Agents.Abstractions"] },
        {
            "ReqMapper.Infrastructure",
            ["ReqMapper.Domain", "ReqMapper.Application", "ReqMapper.Agents", "ReqMapper.Agents.Abstractions", "ReqMapper.Agents.Presentation"]
        },
        { "ReqMapper.Api", ["ReqMapper.Application", "ReqMapper.Infrastructure", "ReqMapper.Domain"] },
    };

    [Theory]
    [MemberData(nameof(AllowedReqMapperReferences))]
    public void Assembly_references_only_the_ReqMapper_assemblies_it_is_allowed_to(string assemblyName, string[] allowed)
    {
        Assembly assembly = Layers.All.Single(a => a.GetName().Name == assemblyName);

        string[] actual = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .OfType<string>()
            .Where(name => name.StartsWith("ReqMapper.", StringComparison.Ordinal))
            .ToArray();

        actual.Except(allowed).ShouldBeEmpty($"{assemblyName} has a forbidden dependency.");
    }

    [Fact]
    public void Agents_library_does_not_depend_on_any_host_framework()
    {
        foreach (Assembly assembly in Layers.AgentsLibrary)
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny("Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite")
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(Describe(assembly, result));
        }
    }

    [Fact]
    public void Domain_does_not_depend_on_any_framework()
    {
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Domain)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft", "System.Net.Http", "System.Data")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Domain, result));
    }

    [Fact]
    public void Api_uses_no_Entity_Framework_Core_type()
    {
        // The Api references Microsoft.EntityFrameworkCore.Design only so that `dotnet ef` can use it as
        // the startup project. Persistence belongs to Infrastructure.
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Api)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Api, result));
    }

    [Fact]
    public void Api_uses_only_the_Result_types_from_the_Domain()
    {
        // ADR 0021: the Api may use ReqMapper.Domain.Results and nothing else from the Domain.
        // The forbidden list comes from the Domain assembly, so a new Domain type is forbidden without
        // editing this test. Full type names are listed because the namespace "ReqMapper.Domain" would
        // prefix-match "ReqMapper.Domain.Results" too.
        string[] forbiddenDomainTypes = Layers.Domain.GetTypes()
            .Where(type => !type.IsNested && !IsInResultsNamespace(type))
            .Select(type => type.FullName)
            .OfType<string>()
            .ToArray();

        forbiddenDomainTypes.ShouldNotBeEmpty("The Domain assembly should have types outside Results.");

        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Api)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenDomainTypes)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Api, result));
    }

    [Fact]
    public void Application_uses_no_Entity_Framework_Core_type()
    {
        NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(Layers.Application)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(Layers.Application, result));
    }

    private static bool IsInResultsNamespace(Type type) =>
        type.Namespace is ResultsNamespace || type.Namespace?.StartsWith(ResultsNamespace + ".", StringComparison.Ordinal) == true;

    private static string Describe(Assembly assembly, NetArchTest.Rules.TestResult result) =>
        $"{assembly.GetName().Name} breaks the rule in: {string.Join(", ", result.FailingTypeNames ?? [])}";
}

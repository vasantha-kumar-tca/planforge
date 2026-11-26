using System.Reflection;

namespace ReqMapper.ArchitectureTests;

/// <summary>
/// Design conventions from .claude/rules/csharp.md that the compiler cannot check by itself.
/// </summary>
public sealed class DesignConventionTests
{
    [Fact]
    public void Concrete_classes_are_sealed_unless_designed_for_inheritance()
    {
        foreach (Assembly assembly in Layers.All)
        {
            NetArchTest.Rules.TestResult result = NetArchTest.Rules.Types.InAssembly(assembly)
                .That().AreClasses()
                .And().AreNotAbstract()
                .And().AreNotStatic()
                .And().DoNotHaveName("Program")
                .And().DoNotHaveNameMatching("^<") // compiler-generated
                .Should().BeSealed()
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"{assembly.GetName().Name}: seal these classes or make them abstract: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }
}

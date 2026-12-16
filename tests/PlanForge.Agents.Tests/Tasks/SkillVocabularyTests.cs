using PlanForge.Agents.Tasks;
using static PlanForge.Agents.Tests.TestData.TaskBuilder;

namespace PlanForge.Agents.Tests.Tasks;

public sealed class SkillVocabularyTests
{
    [Fact]
    public void The_vocabulary_holds_the_blueprint_skills_and_the_pool_skills()
    {
        string[] keys = [.. Vocabulary.Entries.Select(entry => entry.SkillKey)];

        keys.ShouldContain("REACT");
        keys.ShouldContain("ASP.NET CORE");
        keys.ShouldContain("ANGULAR");
        keys.ShouldContain("POSTGRESQL");
    }

    [Fact]
    public void A_skill_in_both_the_blueprint_and_the_pool_is_listed_once_with_the_blueprint_name()
    {
        Vocabulary.Entries.Count(entry => entry.SkillKey == "AZURE").ShouldBe(1);
    }

    [Theory]
    [InlineData("react")]
    [InlineData("  React ")]
    [InlineData("REACT")]
    public void A_skill_name_resolves_whatever_its_spelling_of_case_and_spaces(string name)
    {
        Vocabulary.Resolve(name).ShouldBe(new VocabularyEntry("REACT", "React"));
    }

    [Fact]
    public void A_skill_in_neither_the_blueprint_nor_the_pool_does_not_resolve()
    {
        Vocabulary.Resolve("Cobol").ShouldBeNull();
    }
}

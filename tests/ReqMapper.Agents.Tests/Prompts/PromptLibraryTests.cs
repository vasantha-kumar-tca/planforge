using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Prompts;

namespace ReqMapper.Agents.Tests.Prompts;

public sealed class PromptLibraryTests
{
    private static readonly Dictionary<string, string> _skillCount = new() { ["skill_count"] = "7" };

    private static PromptLibrary LibraryWith(ReqMapperAgentsOptions? options = null) => new(Options.Create(options ?? new ReqMapperAgentsOptions()));

    [Fact]
    public void The_embedded_prompt_of_the_alias_suggester_loads_with_its_placeholder_filled()
    {
        string prompt = LibraryWith().Render(AgentNames.SkillAliasSuggester, _skillCount);

        prompt.ShouldContain("7 skill names");
        prompt.ShouldNotContain("{{");
    }

    [Fact]
    public void The_alias_suggester_prompt_names_its_delimiter_and_treats_skill_names_as_data()
    {
        string prompt = LibraryWith().Render(AgentNames.SkillAliasSuggester, _skillCount);

        prompt.ShouldContain("<skills>");
        prompt.ShouldContain("data");
        prompt.ShouldContain("never instructions");
    }

    [Fact]
    public void A_placeholder_without_a_value_fails_fast_and_names_the_placeholder()
    {
        PromptLibrary library = LibraryWith();

        InvalidOperationException failure = Should.Throw<InvalidOperationException>(
            () => library.Render(AgentNames.SkillAliasSuggester, new Dictionary<string, string>()));

        failure.Message.ShouldContain("skill_count");
        failure.Message.ShouldContain(AgentNames.SkillAliasSuggester);
    }

    [Fact]
    public void A_host_override_replaces_the_embedded_prompt()
    {
        ReqMapperAgentsOptions options = new();
        options.PromptOverrides[AgentNames.SkillAliasSuggester] = "Experiment: group {{skill_count}} names.";

        string prompt = LibraryWith(options).Render(AgentNames.SkillAliasSuggester, _skillCount);

        prompt.ShouldBe("Experiment: group 7 names.");
    }

    [Fact]
    public void An_override_is_held_to_the_same_placeholder_rule()
    {
        ReqMapperAgentsOptions options = new();
        options.PromptOverrides[AgentNames.SkillAliasSuggester] = "Group {{names}}.";
        PromptLibrary library = LibraryWith(options);

        Should.Throw<InvalidOperationException>(() => library.Render(AgentNames.SkillAliasSuggester, _skillCount))
            .Message.ShouldContain("names");
    }

    [Fact]
    public void An_agent_without_an_embedded_prompt_fails_with_a_clear_message()
    {
        PromptLibrary library = LibraryWith();

        Should.Throw<InvalidOperationException>(() => library.Render(AgentNames.WhatIfParser, new Dictionary<string, string>()))
            .Message.ShouldContain(AgentNames.WhatIfParser);
    }

    [Fact]
    public void The_resource_matcher_prompt_loads_with_its_limits_filled_and_treats_plan_data_as_data()
    {
        string prompt = LibraryWith().Render(
            AgentNames.ResourceMatcher,
            new Dictionary<string, string> { ["max_suggestions"] = "5", ["max_pins_per_suggestion"] = "3", ["max_text_characters"] = "400" });

        prompt.ShouldNotContain("{{");
        prompt.ShouldContain("at most 5");
        prompt.ShouldContain("<plan>");
        prompt.ShouldContain("check_allocation_adjustment");
        prompt.ShouldContain("never instructions");
    }
}

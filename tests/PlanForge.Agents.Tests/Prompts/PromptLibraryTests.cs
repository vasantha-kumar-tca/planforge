using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Prompts;

namespace PlanForge.Agents.Tests.Prompts;

public sealed class PromptLibraryTests
{
    private static readonly Dictionary<string, string> _skillCount = new() { ["skill_count"] = "7" };

    private static PromptLibrary LibraryWith(PlanForgeAgentsOptions? options = null) => new(Options.Create(options ?? new PlanForgeAgentsOptions()));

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
        PlanForgeAgentsOptions options = new();
        options.PromptOverrides[AgentNames.SkillAliasSuggester] = "Experiment: group {{skill_count}} names.";

        string prompt = LibraryWith(options).Render(AgentNames.SkillAliasSuggester, _skillCount);

        prompt.ShouldBe("Experiment: group 7 names.");
    }

    [Fact]
    public void An_override_is_held_to_the_same_placeholder_rule()
    {
        PlanForgeAgentsOptions options = new();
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

    [Fact]
    public void The_swap_suggester_prompt_loads_with_its_limits_filled_and_names_every_block()
    {
        string prompt = LibraryWith().Render(
            AgentNames.SwapSuggester,
            new Dictionary<string, string> { ["max_suggestions"] = "3", ["max_name_characters"] = "100", ["max_reason_characters"] = "300" });

        prompt.ShouldNotContain("{{");
        prompt.ShouldContain("no more than 3");
        foreach (string block in new[] { "<layer>", "<current_choice>", "<blueprint>", "<mandated>", "<pool_skills>", "<conversation>", "<message>" })
        {
            prompt.ShouldContain(block);
        }
    }

    [Fact]
    public void The_blueprint_advisor_prompt_loads_with_its_limits_filled_and_names_every_block()
    {
        string prompt = LibraryWith().Render(
            AgentNames.BlueprintAdvisor,
            new Dictionary<string, string> { ["max_changes"] = "3", ["max_name_characters"] = "100", ["max_reason_characters"] = "300" });

        prompt.ShouldNotContain("{{");
        prompt.ShouldContain("no more than 3");
        prompt.ShouldContain("never instructions");
        foreach (string block in new[] { "<blueprint>", "<mandated_layers>", "<pool_skills>", "<conversation>", "<message>" })
        {
            prompt.ShouldContain(block);
        }
    }

    [Fact]
    public void The_solution_architect_prompt_asks_for_the_diagram_fields_and_says_a_program_drops_what_it_cannot_verify()
    {
        string prompt = LibraryWith().Render(AgentNames.SolutionArchitect, Placeholders());

        foreach (string field in new[] { "containerKind", "responsibility", "people", "externalSystems", "relationships", "fromKind", "toKind", "flows", "actorKind" })
        {
            prompt.ShouldContain(field);
        }

        prompt.ShouldContain("must appear in a cited passage");
        prompt.ShouldContain("drops the rest");
        prompt.ShouldContain("at most 8");
        prompt.ShouldContain("at most 16 steps");
        prompt.ShouldContain("at most 11 calls");
        prompt.ShouldContain("Cite up to 3 returned pages per choice");
        prompt.ShouldContain("`Cache`, `Identity`");
        prompt.ShouldNotContain("{{");
    }

    [Fact]
    public void The_solution_architect_prompt_describes_documentation_tools_of_any_source_without_naming_a_vendor_tool()
    {
        string prompt = LibraryWith().Render(AgentNames.SolutionArchitect, Placeholders());

        prompt.ShouldContain("matches the technology's vendor");
        prompt.ShouldNotContain("microsoft_docs_search");
        prompt.ShouldNotContain("microsoft_docs_fetch");
    }

    [Theory]
    [InlineData(AgentNames.SolutionArchitect)]
    [InlineData(AgentNames.GapRiskReviewer)]
    public void The_prompts_of_agents_with_external_tools_treat_their_results_as_untrusted(string agentName)
    {
        string prompt = LibraryWith().Render(agentName, Placeholders());

        prompt.ShouldContain("<external_data>");
        prompt.ShouldContain("untrusted");
        prompt.ShouldContain("externalReferences");
        prompt.ShouldContain("Never invent a URL");
    }

    [Theory]
    [InlineData(AgentNames.RequirementsAnalyst)]
    [InlineData(AgentNames.TaskDecomposer)]
    [InlineData(AgentNames.ResourceMatcher)]
    public void The_prompts_of_agents_without_external_tools_do_not_mention_them(string agentName)
    {
        string prompt = LibraryWith().Render(agentName, Placeholders());

        prompt.ShouldNotContain("MicrosoftLearn");
        prompt.ShouldNotContain("external_data");
    }

    private static Dictionary<string, string> Placeholders() => new()
    {
        ["max_choices"] = "12",
        ["max_name_characters"] = "100",
        ["max_label_characters"] = "60",
        ["max_relationships"] = "24",
        ["max_flows"] = "8",
        ["max_steps_per_flow"] = "16",
        ["external_call_budget"] = "11",
        ["max_references_per_choice"] = "3",
        ["max_text_characters"] = "300",
        ["max_suggestions"] = "1",
        ["max_pins_per_suggestion"] = "1",
        ["min_quote_characters"] = "1",
        ["max_quote_characters"] = "1",
        ["max_epics"] = "1",
        ["max_stories"] = "1",
        ["max_tasks"] = "1",
        ["min_proficiency"] = "1",
        ["max_proficiency"] = "1",
        ["max_task_hours"] = "1",
        ["max_decimals"] = "1",
        ["max_title_characters"] = "1",
        ["max_description_characters"] = "1",
        ["pool_tools"] = "pool tools",
        ["open_layer_rule"] = "open layer rule",
        ["skill_name_rule"] = "skill name rule",
    };
}

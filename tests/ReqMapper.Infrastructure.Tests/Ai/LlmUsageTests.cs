using ReqMapper.Infrastructure.Ai;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmUsageTests
{
    [Fact]
    public void Used_profiles_are_those_of_the_default_and_agent_chains_in_first_use_order_without_duplicates()
    {
        LlmUsage.UsedProfiles(LlmSettings.Valid().Bind()).ShouldBe(["Fast", "Reasoning"]);
    }

    [Fact]
    public void A_profile_no_chain_names_is_not_used_and_neither_is_its_endpoint()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Endpoints:Spare:BaseUrl", "https://spare.example.test/v1/")
            .With("Llm:Models:Spare:Endpoint", "Spare")
            .With("Llm:Models:Spare:ModelId", "spare-model");

        LlmUsage.UsedProfiles(settings.Bind()).ShouldBe(["Fast", "Reasoning"]);
        LlmUsage.UsedEndpoints(settings.Bind()).ShouldBe(["Primary", "Secondary"]);
    }

    [Fact]
    public void Used_endpoints_are_those_of_the_used_profiles_and_each_appears_once()
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Models:Reasoning:Endpoint", "Primary");

        LlmUsage.UsedEndpoints(settings.Bind()).ShouldBe(["Primary"]);
    }

    [Fact]
    public void Names_that_do_not_resolve_are_skipped_because_the_validator_reports_them()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Default:Fallbacks:0", "Missing")
            .With("Llm:Models:Reasoning:Endpoint", "Missing");

        LlmUsage.UsedProfiles(settings.Bind()).ShouldBe(["Fast", "Reasoning"]);
        LlmUsage.UsedEndpoints(settings.Bind()).ShouldBe(["Primary"]);
    }

    [Fact]
    public void Profile_names_match_without_regard_to_case_and_keep_the_configured_spelling()
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Default:Model", "fast");

        LlmUsage.UsedProfiles(settings.Bind()).ShouldBe(["Fast", "Reasoning"]);
    }
}

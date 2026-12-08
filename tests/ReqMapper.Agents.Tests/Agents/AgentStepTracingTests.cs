using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.ExternalTools;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Agents;

/// <summary>The span of one agent step: agent name, attempts, outcome and a fixed error description.</summary>
public sealed class AgentStepTracingTests
{
    private const string ValidAnswer = """{"groups":[{"canonicalName":".NET","aliases":["C#"]}]}""";
    private const string SecretAnswer = "the model said something private";

    private static AgentStepRunner Runner() =>
        new(
            Options.Create(new ReqMapperAgentsOptions { MaxRepairAttempts = 1 }),
            new NoExternalToolSource(),
            TimeProvider.System,
            NullLoggerFactory.Instance,
            NullLogger<AgentStepRunner>.Instance);

    private static async Task<Activity> RunStepAsync(ScriptedChatClient client)
    {
        using ActivityRecorder recorder = new();
        using Activity parent = recorder.StartParent();
        AgentStep<AliasProposal> step = new(AgentNames.SkillAliasSuggester, client, "Instructions.", "Message.", AgentsJsonContext.Default.AliasProposal);

        await Runner().RunAsync(step, TestContext.Current.CancellationToken);

        return recorder.Spans.Single(span => span.OperationName == AgentNames.SkillAliasSuggester);
    }

    [Fact]
    public async Task A_valid_first_answer_is_tagged_valid_with_one_attempt()
    {
        Activity span = await RunStepAsync(ScriptedChatClient.Replying(ValidAnswer));

        span.GetTagItem("gen_ai.agent.name").ShouldBe(AgentNames.SkillAliasSuggester);
        span.GetTagItem("reqmapper.attempts").ShouldBe(1);
        span.GetTagItem("reqmapper.step.outcome").ShouldBe("Valid");
        span.Status.ShouldNotBe(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task A_repaired_answer_is_tagged_repaired_with_two_attempts()
    {
        Activity span = await RunStepAsync(ScriptedChatClient.Replying("not json", ValidAnswer));

        span.GetTagItem("reqmapper.attempts").ShouldBe(2);
        span.GetTagItem("reqmapper.step.outcome").ShouldBe("Repaired");
    }

    [Fact]
    public async Task An_unusable_answer_is_an_error_with_a_fixed_description_and_no_model_text()
    {
        Activity span = await RunStepAsync(ScriptedChatClient.Replying(SecretAnswer, SecretAnswer));

        span.GetTagItem("reqmapper.attempts").ShouldBe(2);
        span.GetTagItem("reqmapper.step.outcome").ShouldBe("Unusable");
        span.Status.ShouldBe(ActivityStatusCode.Error);
        span.StatusDescription.ShouldBe("Unusable answer");
        span.TagObjects.Select(tag => tag.Value?.ToString()).ShouldNotContain(value => value != null && value.Contains(SecretAnswer));
    }
}

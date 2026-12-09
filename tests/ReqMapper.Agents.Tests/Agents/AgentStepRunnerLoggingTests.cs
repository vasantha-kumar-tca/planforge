using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.ExternalTools;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Agents;

public sealed class AgentStepRunnerLoggingTests
{
    private const string SecretAnswer = "confidential-answer-text";

    [Fact]
    public async Task An_unusable_answer_warns_without_the_problem_and_keeps_the_problem_at_debug()
    {
        CapturingLogger<AgentStepRunner> logger = new();
        AgentStepRunner runner = new(
            Options.Create(new ReqMapperAgentsOptions { MaxRepairAttempts = 0 }),
            new NoExternalToolSource(),
            TimeProvider.System,
            NullLoggerFactory.Instance,
            logger);
        ScriptedChatClient client = ScriptedChatClient.Replying(SecretAnswer);
        AgentStep<AliasProposal> step = new(AgentNames.SkillAliasSuggester, client, "You are a test agent.", "the user message", AgentsJsonContext.Default.AliasProposal);

        await runner.RunAsync(step, TestContext.Current.CancellationToken);

        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("unusable answer", StringComparison.Ordinal));
        logger.Entries.Where(entry => entry.Level >= LogLevel.Information)
            .ShouldAllBe(entry => !entry.Message.Contains(SecretAnswer, StringComparison.Ordinal) && !entry.Message.Contains("problem:", StringComparison.Ordinal));
        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("problem:", StringComparison.Ordinal));
    }
}

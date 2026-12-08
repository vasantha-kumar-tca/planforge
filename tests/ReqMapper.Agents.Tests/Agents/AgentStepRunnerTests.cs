using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.ExternalTools;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Agents;

public sealed class AgentStepRunnerTests
{
    private const string ValidAnswer = """{"groups":[{"canonicalName":".NET","aliases":["C#"]}]}""";

    private static AgentStepRunner RunnerWith(int maxRepairAttempts) =>
        new(
            Options.Create(new ReqMapperAgentsOptions { MaxRepairAttempts = maxRepairAttempts }),
            new NoExternalToolSource(),
            TimeProvider.System,
            NullLoggerFactory.Instance,
            NullLogger<AgentStepRunner>.Instance);

    private static AgentStep<AliasProposal> StepFor(ScriptedChatClient client) =>
        new(AgentNames.SkillAliasSuggester, client, "You are a test agent.", "the user message", AgentsJsonContext.Default.AliasProposal);

    [Fact]
    public async Task A_valid_answer_is_returned_after_one_call()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(ValidAnswer);

        AgentStepResult<AliasProposal> result = await RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeTrue();
        result.Output.ShouldNotBeNull().Groups.ShouldHaveSingleItem().CanonicalName.ShouldBe(".NET");
        client.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_request_asks_for_a_json_schema_built_from_the_output_record()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(ValidAnswer);

        await RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        ChatResponseFormatJson format = client.Requests.Single().Options.ShouldNotBeNull().ResponseFormat.ShouldBeOfType<ChatResponseFormatJson>();
        string schema = format.Schema.ShouldNotBeNull().GetRawText();
        schema.ShouldContain("canonicalName");
        schema.ShouldContain("aliases");
    }

    [Fact]
    public async Task The_instructions_and_the_user_message_travel_separately()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(ValidAnswer);

        await RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        ChatRequest request = client.Requests.Single();
        request.SystemText.ShouldContain("You are a test agent.");
        request.UserTexts.ShouldBe(["the user message"]);
    }

    [Fact]
    public async Task An_unusable_answer_is_repaired_with_the_problem_named_to_the_model()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying("not json at all", ValidAnswer);

        AgentStepResult<AliasProposal> result = await RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeTrue();
        client.Requests.Count.ShouldBe(2);
        IReadOnlyList<ChatMessage> repairConversation = client.Requests[1].Messages;
        repairConversation.Select(message => message.Role).ShouldBe([ChatRole.User, ChatRole.Assistant, ChatRole.User]);
        repairConversation[1].Text.ShouldBe("not json at all");
        repairConversation[2].Text.ShouldContain("could not be used");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"groups":null}""")]
    [InlineData("""{"groups":[{"canonicalName":".NET"}]}""")]
    [InlineData("""{"groups":[{"canonicalName":null,"aliases":[]}]}""")]
    [InlineData("null")]
    [InlineData("   ")]
    public async Task An_answer_that_breaks_the_schema_is_not_accepted(string answer)
    {
        ScriptedChatClient client = ScriptedChatClient.Replying(answer, answer);

        AgentStepResult<AliasProposal> result = await RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeFalse();
        result.Problem.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task The_step_fails_after_the_repair_budget_is_spent()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying("nope", "still nope");

        AgentStepResult<AliasProposal> result = await RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeFalse();
        result.Output.ShouldBeNull();
        client.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task With_repair_turned_off_an_unusable_answer_fails_after_one_call()
    {
        ScriptedChatClient client = ScriptedChatClient.Replying("nope");

        AgentStepResult<AliasProposal> result = await RunnerWith(0).RunAsync(StepFor(client), TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeFalse();
        client.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_model_failure_reaches_the_caller()
    {
        ScriptedChatClient client = ScriptedChatClient.Failing(new HttpRequestException("down"));

        await Should.ThrowAsync<HttpRequestException>(() => RunnerWith(1).RunAsync(StepFor(client), TestContext.Current.CancellationToken));
    }
}

using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PlanForge.Api.IntegrationTests.Planning;

/// <summary>
/// A fake model for a whole planning run through the real workflow. It tells the agents apart by the delimited block each one is
/// given: the Task Decomposer by its approved blueprint, the Solution Architect by its requirements digest, and the Requirements
/// Analyst by the document sentence it is shown. The analyst reports Go as a mandated technology, so the plan has a skill gap
/// the sample team cannot fill. The decomposer replies with <c>decomposerAnswer</c> on every call and the calls are counted.
/// No network and no real model.
/// </summary>
internal sealed class ScriptedPlanningChatClient(string decomposerAnswer) : IChatClient
{
    public const string MandateSentence = "All services are written in Go.";

    private const string DecomposerInputMarker = "<approved_blueprint>";
    private const string ArchitectInputMarker = "<requirements_digest>";

    private const string ArchitectAnswer =
        """
        {"choices":[
          {"layer":"Backend","technology":"Go","skillName":"Go","technologyRef":"T1","rationale":"The documents require it.","evidenceIds":[],"externalReferences":[],"containerKind":"Other","responsibility":""},
          {"layer":"Hosting","technology":"Azure","skillName":"Azure","technologyRef":null,"rationale":"The team knows it.","evidenceIds":[],"externalReferences":[],"containerKind":"Other","responsibility":""}
        ],"people":[],"externalSystems":[],"relationships":[],"flows":[]}
        """;

    private const string Nothing = """{"capabilities":[],"technologies":[]}""";

    private const string Mandate =
        $$"""{"capabilities":[],"technologies":[{"technology":"Go","stance":"Mandated","statement":"Services are written in Go.","quotes":["{{MandateSentence}}"]}]}""";

    private int _decomposerCalls;

    /// <summary>How many times the Task Decomposer was asked: 1 for a clean run, 2 when its first answer was rejected and repaired.</summary>
    public int DecomposerCalls => Volatile.Read(ref _decomposerCalls);

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatMessage> asked = [.. messages];
        string answer = Answer(asked);

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
    }

    /// <summary>Streams the whole answer as one update: the steps that show draft text ask for a stream.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ChatResponse response = await GetResponseAsync(messages, options, cancellationToken);
        yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private string Answer(List<ChatMessage> asked)
    {
        if (Shows(asked, DecomposerInputMarker))
        {
            Interlocked.Increment(ref _decomposerCalls);
            return decomposerAnswer;
        }

        if (Shows(asked, ArchitectInputMarker))
        {
            return ArchitectAnswer;
        }

        return Shows(asked, MandateSentence) ? Mandate : Nothing;
    }

    private static bool Shows(List<ChatMessage> asked, string text) =>
        asked.Any(message => message.Text.Contains(text, StringComparison.Ordinal));
}

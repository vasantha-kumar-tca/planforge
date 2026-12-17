using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PlanForge.Api.IntegrationTests.Planning;

/// <summary>
/// A fake model for the demo test. As the Solution Architect it proposes one fixed blueprint. As the Requirements Analyst it reads the chunk it is shown and, when the chunk holds
/// the sample's hosting sentence, reports Azure as a Mandated technology quoting that sentence; any other chunk
/// has nothing to report. No network and no real model.
/// </summary>
internal sealed class ImplicitMandateChatClient : IChatClient
{
    public const string MandateSentence = "All services are hosted in the customer's existing Azure tenant and integrate with their Entra ID.";

    private const string Marker = "Azure tenant";
    private const string ArchitectInputMarker = "<requirements_digest>";
    private const string ArchitectAnswer =
        """{"choices":[{"layer":"Hosting","technology":"Azure","skillName":"Azure","technologyRef":"T1","rationale":"The documents require it.","evidenceIds":[],"externalReferences":[],"containerKind":"Other","responsibility":""}],"people":[],"externalSystems":[],"relationships":[],"flows":[]}""";
    private const string Nothing = """{"capabilities":[],"technologies":[]}""";
    private const string Mandate =
        """{"capabilities":[],"technologies":[{"technology":"Azure","stance":"Mandated","statement":"Services run in the customer's Azure tenant.","quotes":["All services are hosted in the customer's existing Azure tenant and integrate with their Entra ID."]}]}""";

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (messages.Any(message => message.Text.Contains(ArchitectInputMarker, StringComparison.Ordinal)))
        {
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, ArchitectAnswer)));
        }

        bool shown = messages.Any(message => message.Role == ChatRole.User && message.Text.Contains(Marker, StringComparison.Ordinal));

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, shown ? Mandate : Nothing)));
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
}

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace PlanForge.Api.IntegrationTests.Planning;

/// <summary>
/// A fake model that plays every agent of a whole planning run for one <see cref="SampleScenario"/>, told apart by the delimited
/// block each is given. The analyst reports the scenario's mandates when the chunk it is shown holds their sentence; the architect
/// chooses every technology of its digest; the deck writer gives a short summary without figures; the decomposer answers with the scenario's task tree; the risk reviewer explains each
/// finding, recommending Hire or Upskill from the candidates C# listed. Any other agent gets an empty answer. No network.
/// </summary>
internal sealed class SampleScenarioChatClient(SampleScenario scenario) : IChatClient
{
    private const string DecomposerInput = "<approved_blueprint>";
    private const string ArchitectInput = "<requirements_digest>";
    private const string RiskReviewInput = "<findings>";
    private const string RiskReviewEnd = "</findings>";
    private const string DeckWriterInput = "<plan_data>";
    private const string DeckSummary = """{"summary":"The plan covers the documented scope with the current team and flags where skills are missing.","sections":[]}""";
    private const string Nothing = """{"capabilities":[],"technologies":[]}""";

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        string asked = Squash(string.Join(' ', messages.Select(message => message.Text)));

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Answer(asked))));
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

    private string Answer(string asked)
    {
        if (asked.Contains(DecomposerInput, StringComparison.Ordinal))
        {
            return scenario.DecomposerAnswer;
        }

        if (asked.Contains(ArchitectInput, StringComparison.Ordinal))
        {
            return ArchitectAnswer(asked);
        }

        if (asked.Contains(DeckWriterInput, StringComparison.Ordinal))
        {
            return DeckSummary;
        }

        if (asked.Contains(RiskReviewInput, StringComparison.Ordinal))
        {
            return RiskReviewAnswer(asked);
        }

        return asked.Contains(scenario.Mandates[0].Sentence, StringComparison.Ordinal) ? AnalystAnswer() : Nothing;
    }

    private string AnalystAnswer()
    {
        JsonArray technologies = [.. scenario.Mandates.Select(mandate => (JsonNode)new JsonObject
        {
            ["technology"] = mandate.Technology,
            ["stance"] = "Mandated",
            ["statement"] = $"The document mandates {mandate.Technology}.",
            ["quotes"] = new JsonArray(mandate.Sentence),
        })];

        return new JsonObject { ["capabilities"] = new JsonArray(), ["technologies"] = technologies }.ToJsonString();
    }

    private static string ArchitectAnswer(string asked)
    {
        JsonElement digest = ReadBlock(asked, ArchitectInput, "</requirements_digest>");
        JsonArray choices = [.. digest.GetProperty("technologies").EnumerateArray().Select(technology => (JsonNode)new JsonObject
        {
            ["layer"] = technology.GetProperty("technology").GetString(),
            ["technology"] = technology.GetProperty("technology").GetString(),
            ["skillName"] = technology.GetProperty("technology").GetString(),
            ["technologyRef"] = technology.GetProperty("ref").GetString(),
            ["rationale"] = "The documents require it.",
            ["evidenceIds"] = new JsonArray(),
            ["externalReferences"] = new JsonArray(),
            ["containerKind"] = "Other",
            ["responsibility"] = "",
        })];

        return new JsonObject
        {
            ["choices"] = choices,
            ["people"] = new JsonArray(),
            ["externalSystems"] = new JsonArray(),
            ["relationships"] = new JsonArray(),
            ["flows"] = new JsonArray(),
        }.ToJsonString();
    }

    private static string RiskReviewAnswer(string asked)
    {
        JsonElement findings = ReadBlock(asked, RiskReviewInput, RiskReviewEnd);
        List<JsonNode> narratives = [];
        foreach (JsonElement unassignable in findings.GetProperty("unassignable").EnumerateArray())
        {
            JsonElement[] candidates = [.. unassignable.GetProperty("upskillCandidates").EnumerateArray()];
            bool upskill = candidates.Length > 0;
            narratives.Add(Narrative(
                unassignable.GetProperty("findingId").GetString(),
                upskill ? "Someone close to the level can be trained." : "Nobody on the team has this skill, so hire for it.",
                upskill ? "Upskill" : "Hire",
                upskill ? candidates[0].GetProperty("memberId").GetString() : null));
        }

        foreach (JsonElement busFactor in findings.GetProperty("busFactor").EnumerateArray())
        {
            narratives.Add(Narrative(busFactor.GetProperty("findingId").GetString(), "One person holds this skill and carries its work.", null, null));
        }

        return new JsonObject { ["narratives"] = new JsonArray([.. narratives]) }.ToJsonString();
    }

    private static JsonObject Narrative(string? findingId, string text, string? recommendation, string? memberId) =>
        new()
        {
            ["findingId"] = findingId,
            ["text"] = text,
            ["recommendation"] = recommendation,
            ["memberId"] = memberId,
            ["externalReferences"] = new JsonArray(),
        };

    /// <summary>The system prompts name their own blocks, so the message block is the last one.</summary>
    private static JsonElement ReadBlock(string asked, string start, string end)
    {
        int from = asked.LastIndexOf(start, StringComparison.Ordinal) + start.Length;
        int to = asked.IndexOf(end, from, StringComparison.Ordinal);
        using JsonDocument block = JsonDocument.Parse(asked[from..to]);

        return block.RootElement.Clone();
    }

    /// <summary>Reads the text the way the document has it: the chunks travel as JSON, so line breaks and apostrophes arrive escaped.</summary>
    private static string Squash(string text) => string.Join(
        ' ', text.Replace("\\n", " ").Replace("\\u0027", "'").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

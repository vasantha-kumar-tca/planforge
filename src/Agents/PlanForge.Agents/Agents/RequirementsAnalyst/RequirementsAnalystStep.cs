using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Prompts;

namespace PlanForge.Agents.Agents.RequirementsAnalyst;

/// <summary>
/// Builds the Requirements Analyst's model call for one chunk and runs it through <see cref="AgentStepRunner"/>.
/// The system prompt is the same for every chunk and carries no document text. The chunk travels as a JSON
/// string inside a delimited block of the user message, and the agent has no tools.
/// </summary>
internal sealed class RequirementsAnalystStep(PromptLibrary prompts, AgentStepRunner runner, IOptions<PlanForgeAgentsOptions> options)
{
    /// <summary>Asks the model what one chunk says. Client exceptions propagate to the caller, who owns them.</summary>
    public Task<AgentStepResult<ChunkAnalysis>> AnalyseAsync(IChatClient client, RequirementsChunk chunk, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(chunk);

        AgentStep<ChunkAnalysis> step = new(
            AgentNames.RequirementsAnalyst,
            client,
            Instructions(),
            ChunkBlock(chunk.Text),
            AgentsJsonContext.Default.ChunkAnalysis);

        return runner.RunAsync(step, cancellationToken);
    }

    private string Instructions()
    {
        PlanForgeAgentsOptions settings = options.Value;
        Dictionary<string, string> values = new()
        {
            ["min_quote_characters"] = settings.MinQuoteCharacters.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["max_quote_characters"] = settings.MaxQuoteCharacters.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        return prompts.Render(AgentNames.RequirementsAnalyst, values);
    }

    /// <summary>
    /// The untrusted chunk as one JSON string in a delimited block. JSON escaping removes line breaks, quotes and
    /// angle brackets, so the text cannot close the block or start a new line of instructions.
    /// </summary>
    private static string ChunkBlock(string text) =>
        $"<chunk>{Environment.NewLine}{JsonSerializer.Serialize(text, AgentsJsonContext.Default.String)}{Environment.NewLine}</chunk>";
}

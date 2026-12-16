using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Prompts;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>
/// Builds the Intake Checker's model call and runs it through <see cref="AgentStepRunner"/>. The system prompt carries no
/// document text. The sample travels as a JSON array of numbered documents inside a delimited block of the user message, and the agent has no tools.
/// </summary>
internal sealed class IntakeCheckerStep(PromptLibrary prompts, AgentStepRunner runner)
{
    /// <summary>Asks the model whether the sample describes one product to build and whether its documents agree. Client exceptions propagate to the caller, who owns them.</summary>
    public Task<AgentStepResult<IntakeVerdict>> JudgeAsync(IChatClient client, IntakeSample sample, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(sample);

        AgentStep<IntakeVerdict> step = new(
            AgentNames.IntakeChecker,
            client,
            Instructions(),
            DocumentsBlock(sample),
            AgentsJsonContext.Default.IntakeVerdict);

        return runner.RunAsync(step, cancellationToken);
    }

    private string Instructions() =>
        prompts.Render(
            AgentNames.IntakeChecker,
            new Dictionary<string, string>
            {
                ["min_questions"] = IntakeLimits.MinQuestions.ToString(CultureInfo.InvariantCulture),
                ["max_questions"] = IntakeLimits.MaxQuestions.ToString(CultureInfo.InvariantCulture),
            });

    /// <summary>
    /// The untrusted sample as a JSON array of <c>{ "document": n, "excerpts": [...] }</c> in a delimited block. File names
    /// are never sent: the model refers to documents by number. JSON escaping removes line breaks, quotes and angle
    /// brackets, so the text cannot close the block or start a new line of instructions.
    /// </summary>
    private static string DocumentsBlock(IntakeSample sample)
    {
        IntakeDocumentView[] views = [.. sample.Documents.Select(document => new IntakeDocumentView(document.Number, document.Excerpts))];

        return $"<documents>{Environment.NewLine}{JsonSerializer.Serialize(views, AgentsJsonContext.Default.IntakeDocumentViewArray)}{Environment.NewLine}</documents>";
    }
}

/// <summary>One document as the model sees it: its number and excerpts, never its file name.</summary>
internal sealed record IntakeDocumentView(int Document, IReadOnlyList<string> Excerpts);

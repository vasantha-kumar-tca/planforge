using Microsoft.Extensions.AI;
using ReqMapper.Agents.Tasks;

namespace ReqMapper.Agents.Tools;

/// <summary>
/// The tool <c>list_skill_vocabulary</c>: lists the skills a task may name, so the Task Decomposer uses the same
/// words as the blueprint and the resource pool. It only reads.
/// </summary>
internal static class ListSkillVocabularyTool
{
    /// <summary>The name the model calls the tool by.</summary>
    public const string Name = "list_skill_vocabulary";

    /// <summary>Creates the tool over one step's vocabulary.</summary>
    public static AIFunction Create(SkillVocabulary vocabulary)
    {
        ArgumentNullException.ThrowIfNull(vocabulary);

        return AIFunctionFactory.Create(
            () => vocabulary.Entries,
            Name,
            "Lists every skill a task may name: the skills of the approved blueprint and of the resource pool. Call it once before you write tasks. "
            + "Takes no arguments. Returns a list of skillKey and skillDisplayName; write the skillDisplayName in each task.");
    }
}

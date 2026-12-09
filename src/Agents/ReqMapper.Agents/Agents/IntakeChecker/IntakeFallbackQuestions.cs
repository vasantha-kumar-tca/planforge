namespace ReqMapper.Agents.Agents.IntakeChecker;

/// <summary>
/// Fixed questions that top up a clarification when the model gave fewer than the minimum. They are written by
/// people, so a model that is off task cannot influence them.
/// </summary>
internal static class IntakeFallbackQuestions
{
    public static IReadOnlyList<string> All { get; } =
    [
        "What should the system or product do, and for whom?",
        "Which features or capabilities must it offer?",
        "Which technologies, platforms or existing systems must it use or work with?",
    ];

    /// <summary>The text shown when the model's summary is blank.</summary>
    public const string FallbackSummary = "The documents do not seem to describe a product, system or piece of software to build.";
}

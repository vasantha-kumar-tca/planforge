using System.Reflection;

namespace ReqMapper.Agents.Presentation.Narrative;

/// <summary>
/// The instructions of the Presentation agent: the body of the embedded <c>Skills/PlanDeck/SKILL.md</c> (ADR 0051). The file keeps the
/// Agent Skill layout (front matter, then the instructions), so it can later be loaded by the framework's skills provider unchanged.
/// </summary>
internal static class PlanDeckSkill
{
    private const string FrontMatterFence = "---";
    private const string ResourceName = "ReqMapper.Agents.Presentation.Skills.PlanDeck.SKILL.md";

    private static readonly Lazy<string> _instructions = new(Load);

    public static string Instructions => _instructions.Value;

    private static string Load()
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded skill '{ResourceName}' was not found.");
        using StreamReader reader = new(stream);

        return WithoutFrontMatter(reader.ReadToEnd());
    }

    private static string WithoutFrontMatter(string text)
    {
        string normalised = text.ReplaceLineEndings("\n");
        if (!normalised.StartsWith(FrontMatterFence + "\n", StringComparison.Ordinal))
        {
            return normalised.Trim();
        }

        int end = normalised.IndexOf("\n" + FrontMatterFence + "\n", FrontMatterFence.Length, StringComparison.Ordinal);

        return end < 0 ? normalised.Trim() : normalised[(end + FrontMatterFence.Length + 2)..].Trim();
    }
}

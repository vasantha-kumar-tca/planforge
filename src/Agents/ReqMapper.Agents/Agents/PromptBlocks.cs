namespace ReqMapper.Agents.Agents;

/// <summary>
/// Builds the delimited blocks of a user message (ADR 0053). The content is JSON, whose escaping removes line breaks,
/// quotes and angle brackets, so no untrusted text can close a block or start a new line of instructions.
/// </summary>
internal static class PromptBlocks
{
    /// <summary>A block named <paramref name="name"/> that holds <paramref name="json"/> on its own lines.</summary>
    public static string Json(string name, string json) => $"<{name}>{Environment.NewLine}{json}{Environment.NewLine}</{name}>";
}

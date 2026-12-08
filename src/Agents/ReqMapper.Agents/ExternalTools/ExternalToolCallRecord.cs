namespace ReqMapper.Agents.ExternalTools;

/// <summary>One external tool call of an agent step.</summary>
/// <param name="SourceName">The source the tool belongs to.</param>
/// <param name="ToolName">The tool's own name.</param>
/// <param name="Outcome">How the call ended.</param>
/// <param name="ResultUrls">The <c>https</c> URLs found in the result the model saw, on an allowed host. Empty unless the call succeeded.</param>
internal sealed record ExternalToolCallRecord(string SourceName, string ToolName, ExternalCallOutcome Outcome, IReadOnlyList<Uri> ResultUrls);

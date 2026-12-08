using ReqMapper.Agents.Abstractions.ExternalTools;

namespace ReqMapper.Agents.ExternalTools;

/// <summary>Counts what the external tools did in one step, from the guard's ledger. The counts are C#, never the model's words.</summary>
internal static class ExternalToolUsageBuilder
{
    /// <summary>
    /// Returns the usage of the step, or <see langword="null"/> when the agent got no tools and no source was unavailable.
    /// A source the agent was given but did not call shows with zero calls.
    /// </summary>
    /// <param name="agentName">The agent that ran the step.</param>
    /// <param name="set">The tools the host handed the step, with the sources it could not reach.</param>
    /// <param name="calls">The calls the guards recorded.</param>
    public static ExternalToolUsage? Build(string agentName, ExternalToolSet set, IReadOnlyList<ExternalToolCallRecord> calls)
    {
        if (set.Tools.Count == 0 && set.UnavailableSources.Count == 0)
        {
            return null;
        }

        IEnumerable<string> names = set.Tools.Select(tool => tool.SourceName)
            .Concat(calls.Select(call => call.SourceName))
            .Concat(set.UnavailableSources)
            .Distinct(StringComparer.Ordinal);

        return new ExternalToolUsage(agentName, [.. names.Select(name => Count(name, set, calls))]);
    }

    private static ExternalSourceUsage Count(string sourceName, ExternalToolSet set, IReadOnlyList<ExternalToolCallRecord> calls)
    {
        ExternalToolCallRecord[] own = [.. calls.Where(call => call.SourceName == sourceName)];

        return new ExternalSourceUsage(
            sourceName,
            own.Length,
            own.Count(call => call.Outcome == ExternalCallOutcome.Rejected),
            own.Count(call => call.Outcome == ExternalCallOutcome.Failed),
            set.UnavailableSources.Contains(sourceName, StringComparer.Ordinal));
    }
}

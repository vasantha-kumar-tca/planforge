namespace ReqMapper.Agents.Abstractions.ExternalTools;

/// <summary>
/// What the external tools did during the steps of one agent, counted by the library from the guard's ledger (never by the
/// model). It is stored with the result it belongs to.
/// </summary>
/// <param name="AgentName">The agent, a constant of <c>AgentNames</c>.</param>
/// <param name="Sources">One entry per external source the agent was given or could not reach.</param>
public sealed record ExternalToolUsage(string AgentName, IReadOnlyList<ExternalSourceUsage> Sources)
{
    /// <summary>Adds the usage of another step of the same agent: counts are summed per source, and a source unavailable in either step stays unavailable.</summary>
    /// <param name="other">The usage to add.</param>
    public ExternalToolUsage Add(ExternalToolUsage other)
    {
        ArgumentNullException.ThrowIfNull(other);

        List<ExternalSourceUsage> merged = [.. Sources];
        foreach (ExternalSourceUsage source in other.Sources)
        {
            int index = merged.FindIndex(existing => existing.SourceName == source.SourceName);
            if (index < 0)
            {
                merged.Add(source);
                continue;
            }

            ExternalSourceUsage current = merged[index];
            merged[index] = new ExternalSourceUsage(
                current.SourceName,
                current.Calls + source.Calls,
                current.Refused + source.Refused,
                current.Failed + source.Failed,
                current.Unavailable || source.Unavailable);
        }

        return new ExternalToolUsage(AgentName, merged);
    }
}

/// <summary>The calls one agent made to one external source.</summary>
/// <param name="SourceName">The source's name.</param>
/// <param name="Calls">Every call the guard saw, refused ones included.</param>
/// <param name="Refused">How many calls the guard refused. A subset of <paramref name="Calls"/>.</param>
/// <param name="Failed">How many calls failed or timed out. A subset of <paramref name="Calls"/>.</param>
/// <param name="Unavailable">Whether the source could not be reached for a step, so the agent worked without it.</param>
public sealed record ExternalSourceUsage(string SourceName, int Calls, int Refused, int Failed, bool Unavailable);

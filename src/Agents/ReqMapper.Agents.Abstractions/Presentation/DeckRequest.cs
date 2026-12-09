namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>Everything a deck shows. The host copies the values from its plan view; the add-on never computes or changes them.</summary>
/// <param name="ProjectName">The project's name, shown on the title slide.</param>
/// <param name="VersionNumber">The plan version's number.</param>
/// <param name="VersionCreatedAt">When the plan version was created.</param>
/// <param name="Tone">Who the deck is for.</param>
/// <param name="ProjectWeeks">The project's duration in weeks.</param>
/// <param name="Totals">The headline figures.</param>
/// <param name="Policy">The planning policy the plan was built with.</param>
/// <param name="Stack">The technology blueprint.</param>
/// <param name="Epics">The epics with their tasks and assignments.</param>
/// <param name="Members">The team members with their utilisation.</param>
/// <param name="SkillGaps">The unassignable work grouped by skill.</param>
/// <param name="Risks">The overload, bus-factor and bottleneck findings.</param>
public sealed record DeckRequest(
    string ProjectName,
    int VersionNumber,
    DateTimeOffset VersionCreatedAt,
    DeckTone Tone,
    decimal ProjectWeeks,
    DeckTotals Totals,
    DeckPolicy Policy,
    IReadOnlyList<DeckStackChoice> Stack,
    IReadOnlyList<DeckEpic> Epics,
    IReadOnlyList<DeckMember> Members,
    IReadOnlyList<DeckSkillGap> SkillGaps,
    IReadOnlyList<DeckRisk> Risks);

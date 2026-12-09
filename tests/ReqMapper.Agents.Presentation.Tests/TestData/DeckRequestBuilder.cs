using ReqMapper.Agents.Abstractions.Presentation;

namespace ReqMapper.Agents.Presentation.Tests.TestData;

/// <summary>Builds a <see cref="DeckRequest"/> with sensible defaults; each test changes what it is about.</summary>
internal sealed class DeckRequestBuilder
{
    private DeckTone _tone = DeckTone.Executive;
    private string _projectName = "Harbourview";
    private DeckStackChoice[] _stack = [Choice("Frontend", "Angular", "Mandated"), Choice("Database", "PostgreSQL", "Proposed")];
    private DeckEpic[] _epics = [Epic("Portal", 3)];
    private DeckMember[] _members = [new DeckMember("Asha", 160m, 120m, 75m), new DeckMember("Ben", 160m, 80m, 50m)];
    private DeckSkillGap[] _gaps = [new DeckSkillGap("Go", 2, 16m, "Hire a Go developer.")];
    private DeckRisk[] _risks = [new DeckRisk("Capacity", "Asha", "Move a task to Ben.")];

    public static DeckStackChoice Choice(string layer, string technology, string origin, bool gap = false) =>
        new(layer, technology, origin, gap, "Because.", [new DeckEvidence("The portal uses " + technology + ".", "requirements.pdf", "page 2")]);

    public static DeckEpic Epic(string title, int taskCount) =>
        new(title, taskCount * 8m, [.. Enumerable.Range(1, taskCount).Select(index => new DeckTask($"{title} task {index}", "C#", 8m, [new DeckAssignment("Asha", 8m)], null))]);

    public DeckRequestBuilder Technical()
    {
        _tone = DeckTone.Technical;

        return this;
    }

    public DeckRequestBuilder Named(string projectName)
    {
        _projectName = projectName;

        return this;
    }

    public DeckRequestBuilder WithStack(params DeckStackChoice[] stack)
    {
        _stack = stack;

        return this;
    }

    public DeckRequestBuilder WithEpics(params DeckEpic[] epics)
    {
        _epics = epics;

        return this;
    }

    public DeckRequestBuilder WithMembers(int count)
    {
        _members = [.. Enumerable.Range(1, count).Select(index => new DeckMember($"Member {index}", 160m, 100m, 62.5m))];

        return this;
    }

    public DeckRequestBuilder WithGaps(int count)
    {
        _gaps = [.. Enumerable.Range(1, count).Select(index => new DeckSkillGap($"Skill {index}", 1, 8m, $"Hire for skill {index}."))];

        return this;
    }

    public DeckRequestBuilder WithRisks(int count)
    {
        _risks = [.. Enumerable.Range(1, count).Select(index => new DeckRisk("Capacity", $"Subject {index}", "Rebalance."))];

        return this;
    }

    public DeckRequestBuilder WithoutGapsAndRisks()
    {
        _gaps = [];
        _risks = [];

        return this;
    }

    public DeckRequest Build()
    {
        int tasks = _epics.Sum(epic => epic.Tasks.Count);
        decimal estimated = _epics.Sum(epic => epic.EstimatedHours);

        return new DeckRequest(
            _projectName,
            3,
            new DateTimeOffset(2026, 3, 14, 9, 0, 0, TimeSpan.Zero),
            _tone,
            6.5m,
            new DeckTotals(_epics.Length, _epics.Length * 2, tasks, estimated, estimated - 16m, 16m, 16m, 2),
            new DeckPolicy(0.8m, 4m, 24m),
            _stack,
            _epics,
            _members,
            _gaps,
            _risks);
    }
}

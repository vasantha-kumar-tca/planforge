using ReqMapper.Agents.Abstractions.Presentation;

namespace ReqMapper.Agents.Presentation.Tests.TestData;

/// <summary>Builds a <see cref="DeckRequest"/> with sensible defaults; each test changes what it is about.</summary>
internal sealed class DeckRequestBuilder
{
    private const int LongLength = 120;
    private const string Filler = "and the long tail of that work";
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

    /// <summary>
    /// The longest showcase plan: 20 epics, 300 tasks, 15 members, 12 skill gaps, 25 risks and long titles.
    /// Members, gaps and totals are computed from the tasks, so they always agree.
    /// </summary>
    public static DeckRequest Northmere(DeckTone tone)
    {
        const int EpicCount = 20;
        const int MemberCount = 15;
        const int GapCount = 12;
        const decimal TaskHours = 8m;

        // Tasks per member, uneven on purpose: the busiest members pass 100% of their 160 hours.
        int[] tasksPerMember = [24, 22, 21, 20, 20, 19, 19, 18, 18, 18, 17, 17, 16, 16, 11];
        string[] members = [.. Enumerable.Range(1, MemberCount).Select(NorthmereMember)];
        string[] gapSkills = [.. Enumerable.Range(1, GapCount).Select(index => Long($"Skill {index} that nobody in the pool has yet"))];
        string[] gapSlots = [.. gapSkills.SelectMany((skill, index) => Enumerable.Repeat(skill, (index % 3) + 1))];

        DeckEpic[] epics = Epics(Slots(members, tasksPerMember, gapSlots, stride: 7), EpicCount, TaskHours, index => Long($"Epic {index} for the regional records programme"), NorthmereTaskTitle);
        DeckTask[] tasks = [.. epics.SelectMany(epic => epic.Tasks)];
        DeckMember[] deckMembers = [.. members.Select(name => MemberFor(name, tasks))];
        DeckSkillGap[] gaps = [.. gapSkills.Select((skill, index) => GapFor(skill, tasks, Long($"Hire or upskill someone for skill {index + 1} before the second sprint starts")))];
        DeckRisk[] risks = [.. Enumerable.Range(1, 25).Select(index => new DeckRisk("Capacity", Long($"Subject {index}"), index == 1 ? Excessive("Rebalance the work of subject 1 across the team") : Long($"Rebalance the work of subject {index} across the team")))];
        DeckStackChoice[] stack = [.. Enumerable.Range(1, 14).Select(index => Choice($"Layer {index}", Long($"Technology {index}"), index % 3 == 0 ? "Mandated" : "Proposed", gap: index % 5 == 0))];

        return new DeckRequestBuilder().WithTone(tone).Named(Long("Northmere regional health records modernisation programme")).WithStack(stack).WithEpics(epics).Members(deckMembers).Gaps(gaps).Risks(risks).Build();
    }

    /// <summary>
    /// A mid-sized plan: 6 epics, 48 tasks, 8 members, 3 skill gaps and 4 risks.
    /// Members, gaps and totals are computed from the tasks, so they always agree.
    /// </summary>
    public static DeckRequest TalentPool(DeckTone tone)
    {
        const decimal TaskHours = 16m;

        // Tasks per member of 160 hours: 10 and 9 tasks are over the 80% ceiling, the rest are under it.
        int[] tasksPerMember = [10, 9, 8, 6, 4, 3, 1, 1];
        string[] members = [.. Enumerable.Range(1, tasksPerMember.Length).Select(index => $"Member {index}")];
        string[] gapSkills = [.. Enumerable.Range(1, 3).Select(index => $"Skill {index}")];
        string[] gapSlots = [.. gapSkills.SelectMany((skill, index) => Enumerable.Repeat(skill, index + 1))];

        DeckEpic[] epics = Epics(Slots(members, tasksPerMember, gapSlots, stride: 5), 6, TaskHours, index => $"Talent pool area {index}", (epic, task) => $"Talent pool area {epic} task {task}");
        DeckTask[] tasks = [.. epics.SelectMany(epic => epic.Tasks)];
        DeckMember[] deckMembers = [.. members.Select(name => MemberFor(name, tasks))];
        DeckSkillGap[] gaps = [.. gapSkills.Select((skill, index) => GapFor(skill, tasks, $"Hire for skill {index + 1}."))];
        DeckRisk[] risks = [.. Enumerable.Range(1, 4).Select(index => new DeckRisk("Capacity", $"Subject {index}", "Rebalance."))];

        return new DeckRequestBuilder().WithTone(tone).Named("TalentPool").WithEpics(epics).Members(deckMembers).Gaps(gaps).Risks(risks).Build();
    }

    private static string NorthmereTaskTitle(int epic, int task) =>
        epic == 1 && task == 1 ? Excessive("Task 1 of epic 1") : Long($"Task {task} of epic {epic}");

    // One slot per task: a skill and the member who gets it, or no member for skill-gap work.
    // Owners are shuffled by a stride coprime with their count, so each epic mixes members; gap slots are spread evenly.
    private static List<TaskSlot> Slots(string[] members, int[] tasksPerMember, string[] gapSlots, int stride)
    {
        string[] owners = [.. members.SelectMany((name, index) => Enumerable.Repeat(name, tasksPerMember[index]))];
        int total = owners.Length + gapSlots.Length;
        List<TaskSlot> slots = [];
        int assigned = 0;
        int gaps = 0;
        for (int position = 0; position < total; position++)
        {
            bool isGap = ((position + 1) * gapSlots.Length / total) > (position * gapSlots.Length / total);
            slots.Add(isGap ? new TaskSlot(gapSlots[gaps++], null) : new TaskSlot("C#", owners[(assigned++ * stride) % owners.Length]));
        }

        return slots;
    }

    private static DeckEpic[] Epics(List<TaskSlot> slots, int epicCount, decimal taskHours, Func<int, string> epicTitle, Func<int, int, string> taskTitle)
    {
        int perEpic = slots.Count / epicCount;

        return [.. Enumerable.Range(1, epicCount).Select(epic =>
        {
            DeckTask[] tasks = [.. slots.Skip((epic - 1) * perEpic).Take(perEpic).Select((slot, index) => TaskFor(slot, taskTitle(epic, index + 1), taskHours))];

            return new DeckEpic(epicTitle(epic), tasks.Sum(task => task.EstimatedHours), tasks);
        })];
    }

    private static DeckTask TaskFor(TaskSlot slot, string title, decimal hours) =>
        slot.Owner is null
            ? new DeckTask(title, slot.Skill, hours, [], "No team member has this skill.")
            : new DeckTask(title, slot.Skill, hours, [new DeckAssignment(slot.Owner, hours)], null);

    private static DeckMember MemberFor(string name, DeckTask[] tasks)
    {
        const decimal AvailableHours = 160m;
        decimal assigned = tasks.SelectMany(task => task.Assignments).Where(assignment => assignment.MemberName == name).Sum(assignment => assignment.Hours);

        return new DeckMember(name, AvailableHours, assigned, AvailableHours == 0m ? null : assigned / AvailableHours * 100m);
    }

    private static DeckSkillGap GapFor(string skill, DeckTask[] tasks, string recommendation)
    {
        DeckTask[] gapTasks = [.. tasks.Where(task => task.SkillName == skill)];

        return new DeckSkillGap(skill, gapTasks.Length, gapTasks.Sum(task => task.EstimatedHours), recommendation);
    }

    private sealed record TaskSlot(string Skill, string? Owner);

    private static string NorthmereMember(int index) => Long($"Team member {index} with a long double-barrelled name");

    // A title of up to 120 characters: the text it is given, then whole filler words, never a word cut in two.
    private static string Long(string text)
    {
        if (text.Length >= LongLength)
        {
            return text;
        }

        string result = text;
        foreach (string word in string.Join(' ', Enumerable.Repeat(Filler, 4)).Split(' '))
        {
            if (result.Length + 1 + word.Length > LongLength)
            {
                break;
            }

            result = $"{result} {word}";
        }

        return result;
    }

    // A text far past any line cap, so a deck shows the "…" of a shortened cell.
    private static string Excessive(string text) => $"{text} {string.Join(' ', Enumerable.Repeat(Filler, 12))}";

    public DeckRequestBuilder WithTone(DeckTone tone)
    {
        _tone = tone;

        return this;
    }

    public DeckRequestBuilder Members(params DeckMember[] members)
    {
        _members = members;

        return this;
    }

    public DeckRequestBuilder Gaps(params DeckSkillGap[] gaps)
    {
        _gaps = gaps;

        return this;
    }

    public DeckRequestBuilder Risks(params DeckRisk[] risks)
    {
        _risks = risks;

        return this;
    }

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
        DeckTask[] tasks = [.. _epics.SelectMany(epic => epic.Tasks)];
        decimal estimated = _epics.Sum(epic => epic.EstimatedHours);
        decimal assigned = tasks.Sum(task => task.Assignments.Sum(assignment => assignment.Hours));

        return new DeckRequest(
            _projectName,
            3,
            new DateTimeOffset(2026, 3, 14, 9, 0, 0, TimeSpan.Zero),
            _tone,
            6.5m,
            new DeckTotals(_epics.Length, _epics.Length * 2, tasks.Length, estimated, assigned, estimated - assigned, _gaps.Sum(gap => gap.Hours), _gaps.Sum(gap => gap.TaskCount)),
            new DeckPolicy(0.8m, 4m, 24m),
            _stack,
            _epics,
            _members,
            _gaps,
            _risks);
    }
}

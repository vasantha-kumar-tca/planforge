using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ReqMapper.Agents.Agents.WhatIfParser;

/// <summary>What the model read from a What-If message: the changes it describes. Unverified.</summary>
/// <param name="Changes">The changes; empty when the message describes none.</param>
/// <param name="Unrecognised">Whether part of the message did not describe a change.</param>
internal sealed record WhatIfProposal(
    [property: JsonRequired, Description("The staffing changes the message describes, in the order written. An empty list when it describes none.")]
    IReadOnlyList<WhatIfProposalChange> Changes,
    [property: JsonRequired, Description("True when part of the message did not describe a staffing change.")]
    bool Unrecognised);

/// <summary>One change as the model wrote it.</summary>
internal sealed record WhatIfProposalChange(
    [property: JsonRequired, Description("One of: leave, weeklyCapacity, addPerson, removePerson, pin, unpin.")]
    string Kind,
    [property: Description("The person's name, copied exactly from the listed people when it matches one, otherwise as the user wrote it. Null when the change names no person.")]
    string? PersonName,
    [property: Description("Leave length in weeks, exactly as the user said it. Null unless the user gave weeks.")]
    decimal? LeaveWeeks,
    [property: Description("Leave length in hours, exactly as the user said it. Null unless the user gave hours.")]
    decimal? LeaveHours,
    [property: Description("Hours a week the user states for weeklyCapacity or addPerson. Null otherwise.")]
    decimal? WeeklyHours,
    [property: Description("The task ID, copied exactly from the listed tasks. Null when no listed task is meant.")]
    string? TaskId,
    [property: Description("The words the user used for a task, when no listed task ID fits. Null otherwise.")]
    string? TaskMention,
    [property: Description("Only for addPerson without a person's name: the person to add. Null otherwise.")]
    WhatIfProposalNewPerson? NewPerson);

/// <summary>A person to add who is not in the lists.</summary>
internal sealed record WhatIfProposalNewPerson(
    [property: JsonRequired, Description("A short plain-text name, for example 'Senior Angular developer'.")]
    string Label,
    [property: JsonRequired, Description("The skills asked for.")]
    IReadOnlyList<WhatIfProposalSkill> Skills);

/// <summary>A skill of a person to add.</summary>
internal sealed record WhatIfProposalSkill(
    [property: JsonRequired, Description("The skill name as written.")]
    string Skill,
    [property: Description("junior, mid or senior when the user said a level. Null otherwise.")]
    string? Seniority,
    [property: Description("A proficiency from 1 to 5 only when the user stated one. Null otherwise.")]
    int? Proficiency);

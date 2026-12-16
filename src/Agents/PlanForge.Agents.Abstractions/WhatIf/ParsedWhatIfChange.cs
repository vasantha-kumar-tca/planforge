namespace PlanForge.Agents.Abstractions.WhatIf;

/// <summary>
/// One change the model read from the message, with the words the user used. Nothing here is checked against a plan:
/// names are unresolved and hours are as said.
/// </summary>
/// <param name="Kind">One of <c>leave</c>, <c>weeklyCapacity</c>, <c>addPerson</c>, <c>removePerson</c>, <c>pin</c>, <c>unpin</c>.</param>
/// <param name="PersonName">The person as the user wrote the name, copied from the people list when it matches one.</param>
/// <param name="LeaveWeeks">The leave length in weeks, when the user said weeks.</param>
/// <param name="LeaveHours">The leave length in hours, when the user said hours.</param>
/// <param name="WeeklyHours">The weekly hours asked for.</param>
/// <param name="TaskId">The ID of a task from the request, when the message names one.</param>
/// <param name="TaskMention">The words the user used for a task that has no ID in the message.</param>
/// <param name="NewPerson">The description of a placeholder person to add, for <c>addPerson</c> without a name.</param>
public sealed record ParsedWhatIfChange(
    string Kind,
    string? PersonName,
    decimal? LeaveWeeks,
    decimal? LeaveHours,
    decimal? WeeklyHours,
    string? TaskId,
    string? TaskMention,
    ParsedNewPerson? NewPerson);

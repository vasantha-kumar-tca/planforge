namespace PlanForge.Application.Models.Plans;

/// <summary>The chart series, computed over the tasks in scope of the filter. Each has a table alternative in the UI.</summary>
public sealed record PlanChartsResponse(
    IReadOnlyList<HoursSplitRowResponse> HoursByEpic,
    IReadOnlyList<PersonLoadResponse> PeopleLoad,
    IReadOnlyList<HoursSplitRowResponse> HoursByLayer,
    IReadOnlyList<HoursSplitRowResponse> HoursBySkill);

namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// One bar of a chart: the hours of a group of tasks split by status. <c>TotalHours = AssignedHours + UnassignedHours +
/// SkillGapHours</c>. For an epic the key is its id and the label its title; for a layer both are the layer; for a
/// skill the key is the skill key and the label the skill name.
/// </summary>
public sealed record HoursSplitRowResponse(
    string Key,
    string Label,
    decimal AssignedHours,
    decimal UnassignedHours,
    decimal SkillGapHours,
    decimal TotalHours);

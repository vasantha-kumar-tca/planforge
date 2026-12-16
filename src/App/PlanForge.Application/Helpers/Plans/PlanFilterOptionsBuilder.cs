using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.Plans;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// The choices of the filter bar, always over the whole plan so a filter never hides the way back. People are the
/// members with any assignment, by name (a deleted member last), then id. Layers are the layers the tasks use, in
/// blueprint order; a layer outside the blueprint comes after them, by name.
/// </summary>
public static class PlanFilterOptionsBuilder
{
    public static PlanFilterOptionsResponse Build(
        PlanContent content, IReadOnlyList<ClassifiedTask> tasks, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(names);

        return new PlanFilterOptionsResponse(People(tasks, names), Layers(content, tasks));
    }

    private static List<MemberOptionResponse> People(IReadOnlyList<ClassifiedTask> tasks, IReadOnlyDictionary<Guid, string> names) =>
    [
        .. tasks
            .SelectMany(task => task.Assignments)
            .Select(assignment => assignment.MemberId.Value)
            .Distinct()
            .Select(member => new MemberOptionResponse(member, names.GetValueOrDefault(member)))
            .OrderBy(option => option.MemberName is null)
            .ThenBy(option => option.MemberName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(option => option.MemberId),
    ];

    private static List<string> Layers(PlanContent content, IReadOnlyList<ClassifiedTask> tasks)
    {
        List<string> blueprintOrder = [.. content.Blueprint.Choices.Select(choice => choice.Layer)];

        return
        [
            .. tasks
                .Select(task => task.Task.Layer)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(layer => RankOf(blueprintOrder, layer))
                .ThenBy(layer => layer, StringComparer.Ordinal),
        ];
    }

    private static int RankOf(List<string> blueprintOrder, string layer)
    {
        int index = blueprintOrder.IndexOf(layer);
        return index >= 0 ? index : blueprintOrder.Count;
    }
}

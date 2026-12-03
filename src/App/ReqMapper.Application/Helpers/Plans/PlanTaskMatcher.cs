using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// Decides whether a task is in scope of a filter: it passes every filter that is set. The assignee matches the
/// assignees of the task itself, never a story owner. The text matches, ignoring case, the id or title of the task,
/// its story or its epic, so a matching epic or story takes in its tasks.
/// </summary>
public static class PlanTaskMatcher
{
    public static bool Matches(ClassifiedTask classified, PlanStory story, PlanEpic epic, PlanBreakdownFilter filter)
    {
        ArgumentNullException.ThrowIfNull(classified);
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(epic);
        ArgumentNullException.ThrowIfNull(filter);

        PlanTask task = classified.Task;

        return (filter.Assignee is null || classified.Assignments.Any(assignment => assignment.MemberId.Value == filter.Assignee))
            && (filter.Layer is null || string.Equals(task.Layer, filter.Layer, StringComparison.OrdinalIgnoreCase))
            && (filter.Status is null || classified.Status == filter.Status)
            && (filter.Text is null
                || ContainsText(filter.Text, task.TaskId, task.Title)
                || ContainsText(filter.Text, story.StoryId, story.Title)
                || ContainsText(filter.Text, epic.EpicId, epic.Title));
    }

    /// <summary>The tasks that are in scope of the filter, in the order given.</summary>
    public static List<ClassifiedTask> InScope(PlanContent content, IReadOnlyList<ClassifiedTask> tasks, PlanBreakdownFilter filter)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(filter);

        Dictionary<string, PlanStory> stories = content.Stories.ToDictionary(story => story.StoryId);
        Dictionary<string, PlanEpic> epics = content.Epics.ToDictionary(epic => epic.EpicId);

        return
        [
            .. tasks.Where(classified =>
            {
                PlanStory story = stories[classified.Task.StoryId];
                return Matches(classified, story, epics[story.EpicId], filter);
            }),
        ];
    }

    /// <summary>True when the text is in the id or in the title, ignoring case.</summary>
    public static bool ContainsText(string text, string id, string title) =>
        id.Contains(text, StringComparison.OrdinalIgnoreCase) || title.Contains(text, StringComparison.OrdinalIgnoreCase);
}

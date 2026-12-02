using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// Builds the tree of epics and stories over the tasks in scope of a filter, with roll-ups, people and owners.
/// A node with no task in scope is left out. With a filter on, a node whose own id or title does not match the text
/// is context: it is shown only because tasks below it match. Epics, stories and tasks are in key order, numerically.
/// Story owners come from the stored allocation and are shown whatever the filter.
/// </summary>
public static class PlanBreakdownBuilder
{
    public static IReadOnlyList<PlanEpicNodeResponse> Build(
        PlanContent content,
        IReadOnlyList<ClassifiedTask> tasks,
        PlanBreakdownFilter filter,
        IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(names);

        Dictionary<string, PlanStory> stories = content.Stories.ToDictionary(story => story.StoryId);
        Dictionary<string, PlanEpic> epics = content.Epics.ToDictionary(epic => epic.EpicId);
        ILookup<string, ClassifiedTask> inScope = tasks
            .Where(classified =>
            {
                PlanStory story = stories[classified.Task.StoryId];
                return PlanTaskMatcher.Matches(classified, story, epics[story.EpicId], filter);
            })
            .OrderBy(classified => classified.Task.TaskId, PlanKeyComparer.Instance)
            .ToLookup(classified => classified.Task.StoryId);
        Dictionary<string, StoryOwner> owners = content.Allocation.StoryOwners.ToDictionary(owner => owner.StoryId);

        return
        [
            .. content.Epics
                .OrderBy(epic => epic.EpicId, PlanKeyComparer.Instance)
                .Select(epic => BuildEpic(epic, content.Stories, inScope, owners, filter, names))
                .OfType<PlanEpicNodeResponse>(),
        ];
    }

    private static PlanEpicNodeResponse? BuildEpic(
        PlanEpic epic,
        IReadOnlyList<PlanStory> allStories,
        ILookup<string, ClassifiedTask> inScope,
        Dictionary<string, StoryOwner> owners,
        PlanBreakdownFilter filter,
        IReadOnlyDictionary<Guid, string> names)
    {
        List<PlanStory> shown =
        [
            .. allStories
                .Where(story => story.EpicId == epic.EpicId && inScope[story.StoryId].Any())
                .OrderBy(story => story.StoryId, PlanKeyComparer.Instance),
        ];
        if (shown.Count == 0)
        {
            return null;
        }

        List<ClassifiedTask> epicTasks = [.. shown.SelectMany(story => inScope[story.StoryId])];
        List<StoryOwner> shownOwners = [.. shown.Select(story => owners.GetValueOrDefault(story.StoryId)).OfType<StoryOwner>()];

        return new PlanEpicNodeResponse(
            epic.EpicId,
            epic.Title,
            epic.Description,
            IsContext(filter, epic.EpicId, epic.Title),
            PlanRollupCalculator.Rollup(epicTasks),
            PlanRollupCalculator.People(epicTasks, shownOwners, names),
            [.. shown.Select(story => BuildStory(story, [.. inScope[story.StoryId]], owners.GetValueOrDefault(story.StoryId), filter, names))]);
    }

    private static PlanStoryNodeResponse BuildStory(
        PlanStory story,
        List<ClassifiedTask> storyTasks,
        StoryOwner? owner,
        PlanBreakdownFilter filter,
        IReadOnlyDictionary<Guid, string> names) => new(
        story.StoryId,
        story.Title,
        story.Description,
        IsContext(filter, story.StoryId, story.Title),
        owner is null ? null : new StoryOwnerResponse(owner.MemberId.Value, names.GetValueOrDefault(owner.MemberId.Value), owner.StoryHours),
        PlanRollupCalculator.Rollup(storyTasks),
        PlanRollupCalculator.People(storyTasks, owner is null ? [] : [owner], names),
        [.. storyTasks.Select(classified => classified.Task.TaskId)]);

    private static bool IsContext(PlanBreakdownFilter filter, string id, string title) =>
        filter.IsActive && (filter.Text is null || !PlanTaskMatcher.ContainsText(filter.Text, id, title));
}

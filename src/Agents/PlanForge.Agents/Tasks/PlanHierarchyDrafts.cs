namespace PlanForge.Agents.Tasks;

/// <summary>One epic as the hierarchy check sees it: its key and its stories. Entries may be null, as a model's answer can hold nulls.</summary>
/// <param name="Key">The epic's key.</param>
/// <param name="Stories">The epic's stories.</param>
internal sealed record DraftEpic(string Key, IReadOnlyList<DraftStory?> Stories);

/// <summary>One story as the hierarchy check sees it: its key and its tasks, each as a <see cref="TaskNode"/>.</summary>
/// <param name="Key">The story's key.</param>
/// <param name="Tasks">The story's tasks.</param>
internal sealed record DraftStory(string Key, IReadOnlyList<TaskNode?> Tasks);

/// <summary>An epic in the flat view of a hierarchy.</summary>
/// <param name="Key">The epic's key.</param>
internal sealed record FlatEpic(string Key);

/// <summary>A story in the flat view, with the key of the epic it was written in.</summary>
/// <param name="Key">The story's key.</param>
/// <param name="EpicKey">The key of its epic.</param>
internal sealed record FlatStory(string Key, string EpicKey);

/// <summary>A task in the flat view, with the key of the story it was written in.</summary>
/// <param name="Key">The task's key.</param>
/// <param name="StoryKey">The key of its story.</param>
/// <param name="DependsOn">The keys of the tasks it waits for.</param>
internal sealed record FlatTask(string Key, string StoryKey, IReadOnlyList<string> DependsOn);

/// <summary>A hierarchy as three flat lists, in depth-first order, each item naming its parent by key.</summary>
/// <param name="Epics">The epics.</param>
/// <param name="Stories">The stories.</param>
/// <param name="Tasks">The tasks.</param>
internal sealed record FlatHierarchy(IReadOnlyList<FlatEpic> Epics, IReadOnlyList<FlatStory> Stories, IReadOnlyList<FlatTask> Tasks);

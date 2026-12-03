import {
  toEpicDetails,
  toStoryDetails,
  type NodeDetailsView,
  type NodeLink,
} from './plan-node-details';
import { type TaskRowView } from './task-row-view';
import { type PlanEpicNode, type PlanStoryNode } from '../models/plan.model';

/** The node whose details are open, with what its panel shows. */
export type PlanSelection =
  | {
      readonly kind: 'task';
      readonly key: string;
      readonly task: TaskRowView;
      readonly story: NodeLink | null;
      readonly epic: NodeLink | null;
    }
  | { readonly kind: 'story'; readonly key: string; readonly story: NodeDetailsView }
  | { readonly kind: 'epic'; readonly key: string; readonly epic: NodeDetailsView };

interface StoryWithEpic {
  readonly story: PlanStoryNode;
  readonly epic: PlanEpicNode;
}

/** What is open for an API id, or null when the plan no longer has that node. */
export function selectionOf(
  key: string | null,
  tasks: ReadonlyMap<string, TaskRowView>,
  stories: ReadonlyMap<string, StoryWithEpic>,
  epics: ReadonlyMap<string, PlanEpicNode>,
): PlanSelection | null {
  if (key === null) {
    return null;
  }
  const task = tasks.get(key);
  if (task !== undefined) {
    const parents = stories.get(task.storyId);
    return {
      kind: 'task',
      key,
      task,
      story:
        parents === undefined
          ? null
          : { id: task.storyId, label: `${task.storyId} ${parents.story.title}` },
      epic:
        parents === undefined
          ? null
          : { id: task.epicId, label: `${task.epicId} ${parents.epic.title}` },
    };
  }
  const story = stories.get(key);
  if (story !== undefined) {
    return { kind: 'story', key, story: toStoryDetails(story.story, story.epic) };
  }
  const epic = epics.get(key);
  return epic === undefined ? null : { kind: 'epic', key, epic: toEpicDetails(epic) };
}

export function panelHeadingOf(selection: PlanSelection | null): string {
  if (selection?.kind === 'epic') {
    return 'Epic details';
  }
  return selection?.kind === 'story' ? 'Story details' : 'Task details';
}

/**
 * Where focus goes when a saved task no longer matches the filters: its story, its epic or the
 * first row, whichever is still shown. Null when no row is shown.
 */
export function focusKeyAfterLosingTask(
  task: { readonly storyId: string; readonly epicId: string } | undefined,
  shownKeys: readonly string[],
): string | null {
  return (
    [task?.storyId, task?.epicId, shownKeys.at(0)].find(
      (key) => key !== undefined && shownKeys.includes(key),
    ) ?? null
  );
}

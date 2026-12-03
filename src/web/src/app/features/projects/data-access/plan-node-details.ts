import {
  type PlanEpicNode,
  type PlanRollup,
  type PlanStoryNode,
  type StoryOwner,
} from '../models/plan.model';
import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { gapChipsOf } from './plan-tree-rows';
import { type TaskRowView } from './task-row-view';

/** A button-link to another row: its id and the words on the button. */
export interface NodeLink {
  readonly id: string;
  readonly label: string;
}

/** A count with a gap in it is marked with a warning icon next to the words. */
export interface GapFact {
  readonly text: string;
  readonly isGap: boolean;
}

/** One line of the stories table of an epic or the tasks table of a story. */
export interface ChildRowView {
  readonly key: string;
  /** "{id} {title}", the link that opens the child. */
  readonly name: string;
  /** The owner of a story, or who does a task: one line each, so a split task lists every person. */
  readonly who: readonly string[];
  /** How many tasks a story has; empty on a task. */
  readonly tasks: string;
  readonly hours: string;
  /** "2 skill gaps, 1 unassigned", or the status of a task; empty when there is none. */
  readonly status: string;
}

/** What the dialog of an epic or a story shows, as ready-made text. */
export interface NodeDetailsView {
  readonly id: string;
  readonly name: string;
  readonly description: string | null;
  /** The epic above a story; null on an epic. */
  readonly epic: NodeLink | null;
  /** The owner of a story and why; null on an epic. */
  readonly owner: { readonly text: string; readonly hint: string } | null;
  /** How many stories an epic has; null on a story. */
  readonly stories: string | null;
  readonly tasks: string;
  readonly hours: string;
  readonly unassigned: GapFact;
  readonly skillGaps: GapFact;
  /** The stories of an epic or the tasks of a story, as the dialog's table. */
  readonly children: readonly ChildRowView[];
}

const OWNER_HINT = 'Owns the story: most assigned hours in it.';
const NO_OWNER_HINT = 'No task in this story is assigned.';

function hoursText(rollup: PlanRollup): string {
  return (
    `${String(rollup.estimatedHours)} h estimated · ${String(rollup.assignedHours)} h assigned · ` +
    `${String(rollup.unassignedHours)} h unassigned · ${String(rollup.skillGapHours)} h skill gap`
  );
}

function ownerName(owner: StoryOwner | null): string {
  return owner === null ? 'No owner' : (owner.memberName ?? FORMER_MEMBER_NAME);
}

function gapStatus(rollup: PlanRollup): string {
  return gapChipsOf(rollup)
    .map((chip) => chip.label)
    .join(', ');
}

function common(
  id: string,
  node: PlanEpicNode | PlanStoryNode,
): Pick<
  NodeDetailsView,
  'id' | 'name' | 'description' | 'tasks' | 'hours' | 'unassigned' | 'skillGaps'
> {
  return {
    id,
    name: `${id} ${node.title}`,
    description: node.description,
    tasks: String(node.rollup.taskCount),
    hours: hoursText(node.rollup),
    unassigned: {
      text: String(node.rollup.unassignedTaskCount),
      isGap: node.rollup.unassignedTaskCount > 0,
    },
    skillGaps: {
      text: String(node.rollup.skillGapTaskCount),
      isGap: node.rollup.skillGapTaskCount > 0,
    },
  };
}

export function toEpicDetails(epic: PlanEpicNode): NodeDetailsView {
  return {
    ...common(epic.epicId, epic),
    epic: null,
    owner: null,
    stories: String(epic.stories.length),
    children: epic.stories.map((story) => ({
      key: story.storyId,
      name: `${story.storyId} ${story.title}`,
      who: [ownerName(story.owner)],
      tasks: String(story.rollup.taskCount),
      hours: `${String(story.rollup.estimatedHours)} h`,
      status: gapStatus(story.rollup),
    })),
  };
}

export function toStoryDetails(
  story: PlanStoryNode,
  epic: PlanEpicNode,
  tasks: ReadonlyMap<string, TaskRowView>,
): NodeDetailsView {
  const owner = story.owner;
  return {
    ...common(story.storyId, story),
    epic: { id: epic.epicId, label: `${epic.epicId} ${epic.title}` },
    owner: { text: ownerName(owner), hint: owner === null ? NO_OWNER_HINT : OWNER_HINT },
    stories: null,
    children: story.taskIds
      .map((taskId) => tasks.get(taskId))
      .filter((task): task is TaskRowView => task !== undefined)
      .map((task) => ({
        key: task.taskId,
        name: task.name,
        who: task.assigneeLines,
        tasks: '',
        hours: task.hours,
        status: task.chip?.label ?? '',
      })),
  };
}

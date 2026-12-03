import { formatCount } from '../../../shared/format/format-count';
import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { type OverflowMenuItem } from '../../../shared/ui/overflow-menu/overflow-menu';
import {
  type NodePerson,
  type PlanEpicNode,
  type PlanRollup,
  type PlanStoryNode,
  type PlanTask,
  type StoryOwner,
} from '../models/plan.model';
import { type TaskChipView, toTaskRows, type TaskRowView } from './task-row-view';

export type TreeNodeKind = 'epic' | 'story' | 'task';

/** One visible row of the tree grid with every text ready: the template only prints it. */
export interface TreeRowView {
  /** The API's id ("E1", "S1.2", "T7"): unique within a plan version. */
  readonly key: string;
  readonly kind: TreeNodeKind;
  /** The WAI-ARIA `aria-level`: 1 epic, 2 story, 3 task. */
  readonly level: 1 | 2 | 3;
  readonly title: string;
  /** "{id} {title}", the name of the row in labels. */
  readonly name: string;
  readonly parentKey: string | null;
  readonly setSize: number;
  readonly position: number;
  readonly expandable: boolean;
  readonly expanded: boolean;
  /** Shown only because tasks below it match the filters. */
  readonly isContext: boolean;
  readonly layer: string;
  readonly people: string;
  readonly taskCount: string;
  readonly hours: string;
  readonly chip: TaskChipView | null;
  readonly chevronLabel: string;
  readonly moreLabel: string;
  readonly menu: readonly OverflowMenuItem[];
  /** The task behind a task row, with its edit labels; null for epics and stories. */
  readonly task: TaskRowView | null;
}

/** Whether a row is open, asked for every epic and story. */
export type IsExpanded = (key: string, kind: TreeNodeKind) => boolean;

const NODE_MENU: readonly OverflowMenuItem[] = [{ id: 'open', label: 'Open details' }];
const TASK_MENU: readonly OverflowMenuItem[] = [
  { id: 'open', label: 'Open details' },
  { id: 'edit', label: 'Edit estimate' },
];

/** "1 skill gap, 2 unassigned": the counts come from the roll-up, this only picks the words. */
function gapChipOf(rollup: PlanRollup): TaskChipView | null {
  const parts: string[] = [];
  if (rollup.skillGapTaskCount > 0) {
    parts.push(formatCount(rollup.skillGapTaskCount, 'skill gap', 'skill gaps'));
  }
  if (rollup.unassignedTaskCount > 0) {
    parts.push(`${String(rollup.unassignedTaskCount)} unassigned`);
  }
  return parts.length === 0 ? null : { label: parts.join(', '), tone: 'gap' };
}

function peopleText(people: readonly NodePerson[]): string {
  return people.map((person) => person.memberName ?? FORMER_MEMBER_NAME).join(', ');
}

function ownerText(owner: StoryOwner | null): string {
  return owner === null ? 'No owner' : `Owner · ${owner.memberName ?? FORMER_MEMBER_NAME}`;
}

interface Place {
  readonly parentKey: string | null;
  readonly setSize: number;
  readonly position: number;
}

function nodeRow(
  kind: 'epic' | 'story',
  node: PlanEpicNode | PlanStoryNode,
  place: Place,
  expanded: boolean,
): TreeRowView {
  const key = 'epicId' in node ? node.epicId : node.storyId;
  const name = `${key} ${node.title}`;
  const isEpic = kind === 'epic';
  return {
    key,
    kind,
    level: isEpic ? 1 : 2,
    title: node.title,
    name,
    ...place,
    expandable: true,
    expanded,
    isContext: node.isContext,
    layer: '',
    people: 'owner' in node ? ownerText(node.owner) : peopleText(node.people),
    taskCount: String(node.rollup.taskCount),
    hours: `${String(node.rollup.estimatedHours)} h`,
    chip: gapChipOf(node.rollup),
    chevronLabel: `${expanded ? 'Collapse' : 'Expand'} ${name}`,
    moreLabel: `More actions for ${name}`,
    menu: NODE_MENU,
    task: null,
  };
}

function taskRow(task: TaskRowView, place: Place): TreeRowView {
  return {
    key: task.taskId,
    kind: 'task',
    level: 3,
    title: task.title,
    name: task.name,
    ...place,
    expandable: false,
    expanded: false,
    isContext: false,
    layer: task.layer,
    people: task.assigneeText,
    taskCount: '',
    hours: task.hours,
    chip: task.chip,
    chevronLabel: '',
    moreLabel: task.moreLabel,
    menu: TASK_MENU,
    task,
  };
}

function storyRows(
  story: PlanStoryNode,
  place: Place,
  tasks: ReadonlyMap<string, TaskRowView>,
  isExpanded: IsExpanded,
): TreeRowView[] {
  const open = isExpanded(story.storyId, 'story');
  const rows = [nodeRow('story', story, place, open)];
  if (open) {
    const children = story.taskIds
      .map((taskId) => tasks.get(taskId))
      .filter((task): task is TaskRowView => task !== undefined);
    children.forEach((task, index) => {
      rows.push(
        taskRow(task, { parentKey: story.storyId, setSize: children.length, position: index + 1 }),
      );
    });
  }
  return rows;
}

/**
 * Flattens the API's epic → story → task tree into the rows that are visible: the children of a
 * collapsed row are left out. Order, texts and numbers are the API's; a story's `taskIds` are
 * looked up in the plan-wide tasks. No row is added up or matched here.
 */
export function toTreeRows(
  epics: readonly PlanEpicNode[],
  planTasks: readonly PlanTask[],
  isExpanded: IsExpanded,
): TreeRowView[] {
  const tasks = new Map(toTaskRows(planTasks).map((task) => [task.taskId, task]));
  return epics.flatMap((epic, epicIndex) => {
    const open = isExpanded(epic.epicId, 'epic');
    const rows = [
      nodeRow(
        'epic',
        epic,
        { parentKey: null, setSize: epics.length, position: epicIndex + 1 },
        open,
      ),
    ];
    if (open) {
      epic.stories.forEach((story, storyIndex) => {
        rows.push(
          ...storyRows(
            story,
            { parentKey: epic.epicId, setSize: epic.stories.length, position: storyIndex + 1 },
            tasks,
            isExpanded,
          ),
        );
      });
    }
    return rows;
  });
}

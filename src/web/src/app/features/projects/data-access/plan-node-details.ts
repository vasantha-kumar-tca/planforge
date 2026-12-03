import { formatCount } from '../../../shared/format/format-count';
import {
  type NodePerson,
  type PlanEpicNode,
  type PlanRollup,
  type PlanStoryNode,
} from '../models/plan.model';
import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';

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

/** What the details panel of an epic or a story shows, as ready-made text. */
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
  readonly peopleLabel: string;
  readonly people: readonly string[];
}

const OWNER_HINT = 'Owner is the person with the most assigned hours in this story.';
const NO_OWNER_HINT = 'No task in this story is assigned.';

function hoursText(rollup: PlanRollup): string {
  return (
    `${String(rollup.estimatedHours)} h estimated · ${String(rollup.assignedHours)} h assigned · ` +
    `${String(rollup.unassignedHours)} h unassigned · ${String(rollup.skillGapHours)} h skill gap`
  );
}

function memberName(person: NodePerson): string {
  return person.memberName ?? FORMER_MEMBER_NAME;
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
    peopleLabel: 'People',
    people: epic.people.map((person) => {
      const owns =
        person.ownedStoryCount > 0
          ? `, owns ${formatCount(person.ownedStoryCount, 'story', 'stories')}`
          : '';
      return `${memberName(person)} · ${String(person.assignedHours)} h${owns}`;
    }),
  };
}

export function toStoryDetails(story: PlanStoryNode, epic: PlanEpicNode): NodeDetailsView {
  const owner = story.owner;
  return {
    ...common(story.storyId, story),
    epic: { id: epic.epicId, label: `${epic.epicId} ${epic.title}` },
    owner:
      owner === null
        ? { text: 'No owner', hint: NO_OWNER_HINT }
        : { text: owner.memberName ?? FORMER_MEMBER_NAME, hint: OWNER_HINT },
    stories: null,
    peopleLabel: 'Assignees',
    people: story.people.map(
      (person) => `${memberName(person)} · ${String(person.assignedHours)} h`,
    ),
  };
}

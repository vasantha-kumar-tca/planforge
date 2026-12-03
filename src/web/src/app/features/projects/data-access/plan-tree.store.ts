import { Injectable, computed, inject, signal } from '@angular/core';
import { toTreeRows, type IsExpanded } from './plan-tree-rows';
import { type PlanEpicNode, type PlanStoryNode } from '../models/plan.model';
import { PlanStore } from './plan.store';

type Overrides = ReadonlyMap<string, boolean>;

/** The expansion the user chose while one particular set of filters was on. */
interface FilteredExpansion {
  readonly filterKey: string;
  readonly overrides: Overrides;
}

const NO_OVERRIDES: Overrides = new Map();

/**
 * Which epics and stories of the plan tree are open, and the visible rows that follow from it.
 * Without filters epics start open and stories closed; with filters every row of the result starts
 * open so each match is visible. The user's choices are kept apart for the two cases, so clearing
 * the filters brings back the expansion the user had before the first filter. A new plan version
 * keeps the choices (they are keyed by the API's ids). Provided with the plan store, per project.
 */
@Injectable()
export class PlanTreeStore {
  private readonly plan = inject(PlanStore);
  private readonly unfiltered = signal<Overrides>(NO_OVERRIDES);
  private readonly filtered = signal<FilteredExpansion>({
    filterKey: '',
    overrides: NO_OVERRIDES,
  });

  private readonly filterKey = computed(() => JSON.stringify(this.plan.filter()));
  private readonly overrides = computed<Overrides>(() => {
    if (!this.plan.isFiltered()) {
      return this.unfiltered();
    }
    const filtered = this.filtered();
    return filtered.filterKey === this.filterKey() ? filtered.overrides : NO_OVERRIDES;
  });
  private readonly isExpanded = computed<IsExpanded>(() => {
    const overrides = this.overrides();
    const openByDefault = this.plan.isFiltered();
    return (key, kind) => overrides.get(key) ?? (openByDefault || kind === 'epic');
  });

  /** The visible rows, in the API's order. */
  readonly rows = computed(() =>
    toTreeRows(this.plan.epics(), this.plan.plan()?.tasks ?? [], this.isExpanded()),
  );
  readonly epicsById = computed<ReadonlyMap<string, PlanEpicNode>>(
    () => new Map(this.plan.epics().map((epic) => [epic.epicId, epic])),
  );
  /** Each story with the epic it sits in. */
  readonly storiesById = computed<
    ReadonlyMap<string, { readonly story: PlanStoryNode; readonly epic: PlanEpicNode }>
  >(
    () =>
      new Map(
        this.plan
          .epics()
          .flatMap((epic) =>
            epic.stories.map((story) => [story.storyId, { story, epic }] as const),
          ),
      ),
  );

  /** The ids of every epic, story and task the filters leave, whether its row is open or not. */
  readonly shownKeys = computed<ReadonlySet<string>>(
    () =>
      new Set(
        this.plan
          .epics()
          .flatMap((epic) => [
            epic.epicId,
            ...epic.stories.flatMap((story) => [story.storyId, ...story.taskIds]),
          ]),
      ),
  );

  /** Opens a closed epic or story and closes an open one. */
  toggle(key: string): void {
    const row = this.rows().find((candidate) => candidate.key === key);
    if (row?.expandable === true) {
      this.apply([[key, !row.expanded]]);
    }
  }

  expandAll(): void {
    const epics = this.plan.epics();
    this.apply([
      ...epics.map((epic) => [epic.epicId, true] as const),
      ...epics.flatMap((epic) => epic.stories.map((story) => [story.storyId, true] as const)),
    ]);
  }

  /** Closes every epic; stories keep their own state for when their epic opens again. */
  collapseAll(): void {
    this.apply(this.plan.epics().map((epic) => [epic.epicId, false] as const));
  }

  /** Opens the epic and story above a node, so its row is visible. */
  reveal(key: string): void {
    const task = this.plan.tasksById().get(key);
    const story = task === undefined ? this.storiesById().get(key) : undefined;
    const parents: [string, boolean][] = [];
    if (task !== undefined) {
      parents.push([task.storyId, true], [task.epicId, true]);
    } else if (story !== undefined) {
      parents.push([story.epic.epicId, true]);
    }
    this.apply(parents);
  }

  private apply(changes: readonly (readonly [string, boolean])[]): void {
    const merged = new Map([...this.overrides(), ...changes]);
    if (this.plan.isFiltered()) {
      this.filtered.set({ filterKey: this.filterKey(), overrides: merged });
    } else {
      this.unfiltered.set(merged);
    }
  }
}

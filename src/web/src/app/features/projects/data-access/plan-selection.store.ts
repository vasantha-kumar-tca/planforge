import { Injectable, computed, inject, signal } from '@angular/core';
import { PlanCommentaryStore } from './plan-commentary.store';
import { PlanStore } from './plan.store';
import { PlanTreeStore } from './plan-tree.store';
import { selectionOf } from './plan-selection';
import { toTaskCommentary, type TaskCommentaryView } from './commentary-view';
import { type TaskRowView, toTaskRows } from './task-row-view';

/**
 * The epic, story or task whose details are open in the dialog, by the API's id. It becomes null
 * on `close()` and reads as null once the plan no longer has the node. Provided with the plan store.
 */
@Injectable()
export class PlanSelectionStore {
  private readonly plan = inject(PlanStore);
  private readonly commentary = inject(PlanCommentaryStore);
  private readonly tree = inject(PlanTreeStore);
  private readonly key = signal<string | null>(null);

  /** The id of the open node, even when the plan no longer has it. */
  readonly selectedKey = this.key.asReadonly();

  private readonly taskRows = computed(
    () => new Map(toTaskRows(this.plan.plan()?.tasks ?? []).map((row) => [row.taskId, row])),
  );

  /** The open node with what its dialog shows; null when nothing is open. */
  readonly selection = computed(() =>
    selectionOf(this.key(), this.taskRows(), this.tree.storiesById(), this.tree.epicsById()),
  );
  /** The open node is in the plan, but the filters leave it out of the tree. */
  readonly hiddenByFilters = computed(() => {
    const key = this.key();
    return this.selection() !== null && key !== null && !this.tree.shownKeys().has(key);
  });
  /** The "Why" of the open task; null when no task is open. */
  readonly taskCommentary = computed<TaskCommentaryView | null>(() => {
    const selection = this.selection();
    if (selection?.kind !== 'task') {
      return null;
    }
    // An older version has no request: its explanations are the stored ones, or none.
    if (this.plan.isReadOnly() && this.commentary.commentary() === null) {
      return { state: 'currentOnly', explanations: [], skillGroupingHint: null, namedIn: null };
    }
    return toTaskCommentary(
      selection.key,
      this.commentary.viewState(),
      this.commentary.commentary(),
    );
  });

  /** The task row for a task id, as the dialog shows it. */
  taskRow(taskId: string): TaskRowView | undefined {
    return this.taskRows().get(taskId);
  }

  open(key: string): void {
    this.key.set(key);
  }

  close(): void {
    this.key.set(null);
  }
}

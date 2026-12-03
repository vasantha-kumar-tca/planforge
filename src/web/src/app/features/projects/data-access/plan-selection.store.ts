import { Injectable, computed, inject, signal } from '@angular/core';
import { PlanCommentaryStore } from './plan-commentary.store';
import { PlanStore } from './plan.store';
import { PlanTreeStore } from './plan-tree.store';
import { panelHeadingOf, selectionOf } from './plan-selection';
import { toTaskCommentary, type TaskCommentaryView } from './commentary-view';
import { type TaskRowView, toTaskRows } from './task-row-view';

/**
 * The epic, story or task whose details are open in the panel, by the API's id. It becomes null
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

  /** The open node with what its panel shows; null when nothing is open. */
  readonly selection = computed(() =>
    selectionOf(this.key(), this.taskRows(), this.tree.storiesById(), this.tree.epicsById()),
  );
  /** The "Why" of the open task; null when no task is open. */
  readonly taskCommentary = computed<TaskCommentaryView | null>(() => {
    const selection = this.selection();
    return selection?.kind === 'task'
      ? toTaskCommentary(selection.key, this.commentary.viewState(), this.commentary.commentary())
      : null;
  });
  readonly panelHeading = computed(() => panelHeadingOf(this.selection()));

  /** The task row for a task id, as the panel shows it. */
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

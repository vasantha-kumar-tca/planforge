import { Injectable, computed, inject, signal } from '@angular/core';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanPageFocus, type PinOrigin } from './plan-page-focus';

/**
 * Pinning a task to a person from the Plan tab: which task the dialog is open for, the call to the
 * store, and where focus goes afterwards. The API recalculates the assignments; nothing is decided here.
 * Provided by the Plan tab page.
 */
@Injectable()
export class PlanPinFlow {
  private readonly plan = inject(PlanStore);
  private readonly planning = inject(PlanningRunStore);
  private readonly focus = inject(PlanPageFocus);
  private readonly taskId = signal<string | null>(null);
  private origin: PinOrigin = 'row';

  /** The task the pin dialog is open for; null when it is closed. */
  readonly dialogTask = computed(() => {
    const taskId = this.taskId();
    return taskId === null ? null : (this.plan.tasksById().get(taskId) ?? null);
  });
  /** The task being unpinned from the details (the dialog covers a pin). */
  readonly unpinningTaskId = computed(() =>
    this.taskId() === null ? this.plan.pinningTaskId() : null,
  );

  open(taskId: string, origin: PinOrigin): void {
    this.origin = origin;
    this.plan.dismissPinError();
    this.taskId.set(taskId);
  }

  cancel(): void {
    const taskId = this.taskId();
    this.taskId.set(null);
    this.plan.dismissPinError();
    if (taskId !== null) {
      this.focus.afterPinCancelled(taskId, this.origin);
    }
  }

  async pin(memberId: string): Promise<void> {
    const taskId = this.taskId();
    if (taskId !== null) {
      await this.change(taskId, memberId);
    }
  }

  async unpin(taskId: string, origin: PinOrigin): Promise<void> {
    this.origin = origin;
    await this.change(taskId, null);
  }

  private async change(taskId: string, memberId: string | null): Promise<void> {
    this.planning.dismissError();
    // A pin made from the node dialog is only spoken: a toast would sit under its backdrop.
    const outcome = await this.plan.changePin(
      taskId,
      memberId,
      this.origin === 'dialog' ? 'notice' : 'success',
    );
    // A message the dialog shows keeps the dialog open; anything else closes it.
    if (outcome !== 'invalid' && outcome !== 'failed') {
      this.taskId.set(null);
    }
    this.focus.afterWrite(outcome, () => {
      this.focus.afterPin(taskId, this.origin);
    });
  }
}

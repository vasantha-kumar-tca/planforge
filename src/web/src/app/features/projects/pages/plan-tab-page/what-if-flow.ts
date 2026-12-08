import { ElementRef, Injectable, Injector, afterNextRender, inject, signal } from '@angular/core';
import { type CompareChoice } from '../../components/plan-versions-dialog/plan-versions-dialog.component';
import { PlanStore } from '../../data-access/plan.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { WhatIfStore } from '../../data-access/what-if.store';
import { PlanVersionsFlow } from './plan-versions-flow';

/**
 * What the Plan tab does with the Rebalance chat: opens and closes it, and moves focus after each
 * step (first option of a question, the Compare button after an apply, the box after a discard).
 * Closing returns focus to the Rebalance button through the dialog. Provided by the Plan tab page.
 */
@Injectable()
export class WhatIfFlow {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly store = inject(WhatIfStore);
  private readonly plan = inject(PlanStore);
  private readonly versions = inject(PlanVersionsStore);
  private readonly versionsFlow = inject(PlanVersionsFlow);
  private readonly openState = signal(false);

  readonly isOpen = this.openState.asReadonly();

  open(projectId: string): void {
    this.store.enter(projectId);
    this.openState.set(true);
    this.afterRender(() => {
      this.focus('[data-what-if-input] textarea');
    });
  }

  close(): void {
    this.openState.set(false);
  }

  async send(message: string): Promise<void> {
    await this.store.send(message);
    this.focusFirstOption();
  }

  async choose(changeIndex: number, memberId: string): Promise<void> {
    await this.store.choose(changeIndex, memberId);
    this.focusFirstOption();
  }

  async apply(): Promise<void> {
    const saved = await this.store.apply();
    if (saved) {
      this.afterRender(() => {
        this.focusLast('[data-what-if-compare]');
      });
    }
  }

  discard(): void {
    this.store.discard();
    this.afterRender(() => {
      this.focus('[data-what-if-input] textarea');
    });
  }

  async retry(): Promise<void> {
    await this.store.retry();
    this.focusFirstOption();
  }

  compare(projectId: string, choice: CompareChoice): void {
    this.versionsFlow.compare(projectId, choice);
  }

  /** Reads the plan again after it moved on, then drops the failure that asked for it. */
  async reload(projectId: string): Promise<void> {
    await this.plan.loadLatest(projectId);
    await this.versions.loadList(projectId);
    this.store.dismissErrors();
  }

  private focusFirstOption(): void {
    this.afterRender(() => {
      this.focus('[data-what-if-first-option]');
    });
  }

  private focus(selector: string): void {
    this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus();
  }

  private focusLast(selector: string): void {
    const found = this.host.nativeElement.querySelectorAll<HTMLElement>(selector);
    Array.from(found).at(-1)?.focus();
  }

  private afterRender(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }
}

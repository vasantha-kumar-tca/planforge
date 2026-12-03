import { Injectable, Injector, afterNextRender, inject } from '@angular/core';
import { focusKeyAfterLosingTask } from '../../data-access/plan-selection';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { type EstimateOutcome } from '../../data-access/plan-store-state';
import { PlanStore } from '../../data-access/plan.store';
import { type PlanView } from '../../plan-page-view';

/** What the page lets the focus rules reach: the parts of the view that can take focus. */
export interface PlanFocusTargets {
  readonly tree: () => TreeFocus | undefined;
  readonly errorState: () => { focusHeading(): void } | undefined;
  readonly commentary: () => { focusDisclosure(): void } | undefined;
  readonly alertLink: () => HTMLElement | undefined;
  readonly pinControl: () => { focusPinButton(): void } | undefined;
  readonly heading: () => HTMLElement | undefined;
  readonly host: () => HTMLElement;
}

interface TreeFocus {
  focusRow(key: string): void;
  focusEditButton(taskId: string): void;
  focusMoreButton(taskId: string): void;
}

/** The control a pin was started from: the details panel's button, or the row's More menu. */
export type PinOrigin = 'row' | 'panel';

/**
 * Where keyboard focus goes after a write on the Plan tab. A control that was pressed is often
 * gone once the plan is replaced, so each outcome names the control that takes over. Provided by
 * the Plan tab page, which hands over its focusable parts with `attach()`.
 */
@Injectable()
export class PlanPageFocus {
  private readonly injector = inject(Injector);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly plan = inject(PlanStore);
  private readonly tree = inject(PlanTreeStore);
  private readonly selected = inject(PlanSelectionStore);
  private targets: PlanFocusTargets | null = null;
  /** The user watched the run: it stays set through the loading of the plan that follows. */
  private watchedTheRun = false;

  attach(targets: PlanFocusTargets): void {
    this.targets = targets;
  }

  /** Runs `callback` once the view shows the new state. */
  whenRendered(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }

  /**
   * The plan arrived while the user watched the run: the heading takes focus, unless the user has
   * moved on. The view goes from the run through loading to the plan, so the flag outlasts loading.
   */
  planViewChanged(view: PlanView): void {
    if (view === 'loading') {
      return;
    }
    const watched = this.watchedTheRun;
    this.watchedTheRun = view === 'run';
    if (watched && view === 'plan') {
      this.whenRendered(() => {
        const active = document.activeElement;
        if (active === null || active === document.body || this.targets?.host().contains(active)) {
          this.heading();
        }
      });
    }
  }

  heading(): void {
    this.targets?.heading()?.focus();
  }

  /** After a pin, unpin or apply: `onSaved` says where a saved write goes; the other outcomes are the same everywhere. */
  afterWrite(outcome: EstimateOutcome, onSaved: () => void): void {
    if (outcome === 'saved') {
      onSaved();
    } else if (outcome === 'reloaded') {
      this.whenRendered(() => {
        this.afterReload();
      });
    } else if (outcome === 'gone') {
      this.whenRendered(() => {
        this.targets?.alertLink()?.focus();
      });
    }
  }

  /** The page heading, or the error state when the reload failed or found no plan. */
  afterReload(): void {
    const status = this.plan.loadStatus();
    if (status === 'failed' || status === 'notFound') {
      this.targets?.errorState()?.focusHeading();
    } else {
      this.heading();
    }
  }

  /** The Edit button; when the filters no longer show the task, its story, its epic or the first row. */
  afterEstimateSaved(taskId: string): void {
    if (this.stillShown(taskId)) {
      this.targets?.tree()?.focusEditButton(taskId);
    } else {
      this.focusFallback(taskId);
    }
  }

  /** The control the pin was started from; when the filters no longer show the task (and so the panel closes), as after an estimate. */
  afterPin(taskId: string, origin: PinOrigin): void {
    if (!this.stillShown(taskId)) {
      this.focusFallback(taskId);
    } else if (origin === 'panel') {
      this.whenRendered(() => {
        this.targets?.pinControl()?.focusPinButton();
      });
    } else {
      this.targets?.tree()?.focusMoreButton(taskId);
    }
  }

  /** The pin dialog closed without saving: back to the control that opened it. */
  afterPinCancelled(taskId: string, origin: PinOrigin): void {
    this.whenRendered(() => {
      if (origin === 'panel') {
        this.targets?.pinControl()?.focusPinButton();
      } else {
        this.targets?.tree()?.focusMoreButton(taskId);
      }
    });
  }

  /** After an apply the control that was pressed is gone. */
  commentary(): void {
    this.targets?.commentary()?.focusDisclosure();
  }

  /** Try again vanishes as the request starts, so focus moves then and not when the model answers. */
  beforeCommentaryRetry(): void {
    this.whenRendered(() => {
      this.commentary();
    });
  }

  private stillShown(taskId: string): boolean {
    return this.tree.rows().some((row) => row.key === taskId);
  }

  private focusFallback(taskId: string): void {
    this.announcer.announce(`${taskId} no longer matches the filters.`);
    const keys = this.tree.rows().map((row) => row.key);
    const fallback = focusKeyAfterLosingTask(this.selected.taskRow(taskId), keys);
    if (fallback !== null) {
      this.targets?.tree()?.focusRow(fallback);
    }
  }
}

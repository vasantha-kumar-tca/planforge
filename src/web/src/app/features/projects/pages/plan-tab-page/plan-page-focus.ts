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
  readonly risks: () => { focusDisclosure(): void } | undefined;
  readonly alertLink: () => HTMLElement | undefined;
  readonly nodeDialog: () => NodeDialogFocus | undefined;
  readonly heading: () => HTMLElement | undefined;
  readonly host: () => HTMLElement;
}

interface NodeDialogFocus {
  focusPinButton(): void;
  focusEditButton(): void;
  focusHoursField(): void;
}

interface TreeFocus {
  focusRow(key: string): void;
  focusMoreButton(taskId: string): void;
}

/** The control a pin was started from: the node dialog's button, or the row's More menu. */
export type PinOrigin = 'row' | 'dialog';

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

  /** The estimate editor closed: back to Edit estimate in the dialog, which stays open even if the filters now hide the task. */
  afterEstimateSaved(): void {
    this.targets?.nodeDialog()?.focusEditButton();
  }

  /** The hours field again, where its message is read. */
  toHoursField(): void {
    this.targets?.nodeDialog()?.focusHoursField();
  }

  /** The control the pin was started from; a task the filters now hide is announced when the pin came from its row. */
  afterPin(taskId: string, origin: PinOrigin): void {
    if (origin === 'dialog') {
      this.whenRendered(() => {
        this.targets?.nodeDialog()?.focusPinButton();
      });
    } else if (this.stillShown(taskId)) {
      this.targets?.tree()?.focusMoreButton(taskId);
    } else {
      this.focusFallback(taskId);
    }
  }

  /** The pin dialog closed without saving: back to the control that opened it. */
  afterPinCancelled(taskId: string, origin: PinOrigin): void {
    this.whenRendered(() => {
      if (origin === 'dialog') {
        this.targets?.nodeDialog()?.focusPinButton();
      } else {
        this.targets?.tree()?.focusMoreButton(taskId);
      }
    });
  }

  /** The node dialog closed: back to the row it showed; when the tree no longer has it, the fallback row. */
  afterNodeDialogClosed(key: string): void {
    this.whenRendered(() => {
      if (this.tree.shownKeys().has(key)) {
        this.targets?.tree()?.focusRow(key);
      } else {
        this.focusFallback(key);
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

  /** Try again vanishes as the request starts, so focus moves to the gaps and risks disclosure then. */
  beforeRisksRetry(): void {
    this.whenRendered(() => {
      this.targets?.risks()?.focusDisclosure();
    });
  }

  /** A person named by a finding: their row in the People table takes focus. Ids start with a digit, so the id is matched as an attribute. */
  toMember(memberId: string): void {
    this.targets?.host().querySelector<HTMLElement>(`[id="member-${memberId}"]`)?.focus();
  }

  private parentsOf(key: string): { storyId: string; epicId: string } | undefined {
    const task = this.selected.taskRow(key);
    if (task !== undefined) {
      return task;
    }
    const story = this.tree.storiesById().get(key);
    return story === undefined ? undefined : { storyId: key, epicId: story.epic.epicId };
  }

  private stillShown(taskId: string): boolean {
    return this.tree.rows().some((row) => row.key === taskId);
  }

  /** A row that is gone (filtered out, or not in a newer version): its story, its epic or the first row. */
  private focusFallback(key: string): void {
    this.announcer.announce(`${key} no longer matches the filters.`);
    const keys = this.tree.rows().map((row) => row.key);
    const fallback = focusKeyAfterLosingTask(this.parentsOf(key), keys);
    if (fallback !== null) {
      this.targets?.tree()?.focusRow(fallback);
    }
  }
}

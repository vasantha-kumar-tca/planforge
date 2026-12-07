import { Location } from '@angular/common';
import { Injectable, Injector, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, type NavigationExtras } from '@angular/router';
import { isBlankKey } from '../../data-access/plan-selection';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanStore } from '../../data-access/plan.store';
import { layoutOf } from '../../plan-page-view';
import { PlanPageFocus } from './plan-page-focus';

/** The query parameter that holds the open epic, story or task (docs/ux/plan-hierarchy.md). */
export const ITEM_PARAM = 'item';

/**
 * The Plan tab's node dialog and its address. `?item=` names the open node and is the one source of
 * truth: opening a row pushes a history entry, so Back closes the dialog; moving inside the dialog
 * replaces the entry; Close and Escape step back when the dialog was opened in this session, else they
 * replace the address without `item`. An item the plan version does not have (or the filters hide) is
 * dropped from the address with a notice. Provided by the Plan tab page, which calls `watchAddress()`.
 */
@Injectable()
export class PlanNodeDialogFlow {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly location = inject(Location);
  private readonly injector = inject(Injector);
  private readonly plan = inject(PlanStore);
  private readonly selected = inject(PlanSelectionStore);
  private readonly tree = inject(PlanTreeStore);
  private readonly focus = inject(PlanPageFocus);
  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });
  /** The item the dialog has shown at least once: when it later vanishes, the dialog says so. */
  private readonly resolvedFor = signal<string | null>(null);
  private openedHere = false;
  /** The control a gaps and risks finding was opened from: focus returns there when the dialog closes. */
  private opener: HTMLElement | null = null;

  /** The open node's id from the address, or null. */
  readonly item = computed(() => this.params().get(ITEM_PARAM));
  /** The dialog shows the node, or says it is gone after a new plan version. */
  readonly isOpen = computed(
    () => this.item() !== null && (this.selected.selection() !== null || this.resolved()),
  );
  /** The hours editor is open for the open task. */
  readonly editing = computed(() => {
    const selection = this.selected.selection();
    return selection?.kind === 'task' && this.plan.editingTaskId() === selection.key;
  });
  /** Why an address's item was dropped; shown inline until the next open. */
  readonly notice = signal<string | null>(null);

  private readonly resolved = computed(() => this.resolvedFor() === this.item());

  /** Starts following the address. The page calls it after its own start-up effects. */
  watchAddress(): void {
    effect(
      () => {
        const item = this.item();
        untracked(() => {
          if (item === null) {
            this.afterClosed();
          } else {
            this.selected.open(item);
          }
        });
      },
      { injector: this.injector },
    );
    effect(
      () => {
        const item = this.item();
        const loaded = this.plan.loadStatus() === 'loaded' && this.plan.plan() !== null;
        const selection = this.selected.selection();
        if (item === null || !loaded) {
          return;
        }
        untracked(() => {
          this.settle(item, selection !== null);
        });
      },
      { injector: this.injector },
    );
  }

  /** A row's name, Enter or More › Open details: a new history entry. */
  open(key: string, opener: HTMLElement | null = null): void {
    if (isBlankKey(key)) {
      return;
    }
    this.notice.set(null);
    this.openedHere = true;
    this.opener = opener;
    void this.router.navigate([], this.address(key, false));
  }

  /** A task named by a finding while Charts is shown: the dialog belongs to Breakdown, so one step changes both. */
  openInBreakdown(key: string, opener: HTMLElement | null): void {
    if (isBlankKey(key)) {
      return;
    }
    this.notice.set(null);
    this.openedHere = true;
    this.opener = opener;
    void this.router.navigate([], {
      ...this.address(key, false),
      queryParams: { view: null, [ITEM_PARAM]: key },
    });
  }

  /** The pencil, F2 or More › Edit estimate: opens the dialog with the editor in it. */
  openForEdit(taskId: string): void {
    if (isBlankKey(taskId)) {
      return;
    }
    this.plan.startEdit(taskId);
    this.open(taskId);
  }

  /** A breadcrumb or table link: the same dialog shows another node, in the same history entry. */
  moveTo(key: string): void {
    if (isBlankKey(key)) {
      return;
    }
    if (this.plan.editingTaskId() !== null) {
      this.plan.cancelEdit();
    }
    this.tree.reveal(key);
    void this.router.navigate([], this.address(key, true));
  }

  /** Close, Escape and the header button. */
  close(): void {
    if (this.openedHere) {
      this.location.back();
    } else {
      void this.router.navigate([], this.address(null, true));
    }
  }

  private settle(item: string, found: boolean): void {
    if (found) {
      if (this.resolvedFor() !== item) {
        this.tree.reveal(item);
        this.resolvedFor.set(item);
      }
    } else if (this.resolvedFor() !== item) {
      const onCharts = layoutOf(this.route.snapshot.queryParamMap.get('view')) === 'charts';
      this.notice.set(onCharts ? null : item);
      void this.router.navigate([], this.address(null, true));
    }
  }

  private afterClosed(): void {
    const key = this.selected.selectedKey();
    const opener = this.opener;
    this.openedHere = false;
    this.opener = null;
    this.selected.close();
    this.resolvedFor.set(null);
    if (this.plan.editingTaskId() !== null) {
      this.plan.cancelEdit();
    }
    if (key === null) {
      return;
    }
    if (opener?.isConnected === true) {
      this.focus.whenRendered(() => {
        opener.focus();
      });
    } else {
      this.focus.afterNodeDialogClosed(key);
    }
  }

  private address(item: string | null, replaceUrl: boolean): NavigationExtras {
    return {
      relativeTo: this.route,
      queryParams: { [ITEM_PARAM]: item },
      queryParamsHandling: 'merge',
      replaceUrl,
    };
  }
}

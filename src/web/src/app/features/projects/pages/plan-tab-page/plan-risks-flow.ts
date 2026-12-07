import { Injectable, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { PlanRisksStore } from '../../data-access/plan-risks.store';
import { layoutOf } from '../../plan-page-view';
import { PlanNodeDialogFlow } from './plan-node-dialog-flow';
import { PlanPageFocus } from './plan-page-focus';

/**
 * What the Plan tab does with the buttons of the gaps and risks region: a task opens in the node
 * dialog, a person takes focus in the People table, both of which belong to Breakdown, and Try again
 * asks the reviewer once more. Below 600px the region is a sheet, which this flow opens and closes.
 * Provided by the Plan tab page.
 */
@Injectable()
export class PlanRisksFlow {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly risks = inject(PlanRisksStore);
  private readonly nodeFlow = inject(PlanNodeDialogFlow);
  private readonly focus = inject(PlanPageFocus);
  private readonly sheet = signal(false);
  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });
  private readonly onCharts = computed(() => layoutOf(this.params().get('view')) === 'charts');

  readonly sheetOpen = this.sheet.asReadonly();

  openSheet(): void {
    this.sheet.set(true);
  }

  closeSheet(): void {
    this.sheet.set(false);
  }

  /** Asks again; focus moves first, as Try again is gone once the request starts. */
  retry(projectId: string): Promise<void> {
    this.focus.beforeRisksRetry();
    return this.risks.retry(projectId);
  }

  /** The control that was pressed gets focus back when the dialog closes, unless it sat in the sheet. */
  showTask(taskId: string): void {
    const fromSheet = this.sheet();
    this.sheet.set(false);
    const active = document.activeElement;
    const opener = !fromSheet && active instanceof HTMLElement ? active : null;
    if (this.onCharts()) {
      this.nodeFlow.openInBreakdown(taskId, opener);
    } else {
      this.nodeFlow.open(taskId, opener);
    }
  }

  async showMember(memberId: string): Promise<void> {
    this.sheet.set(false);
    if (this.onCharts()) {
      await this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { view: null, item: null },
        queryParamsHandling: 'merge',
      });
    }
    this.focus.whenRendered(() => {
      this.focus.toMember(memberId);
    });
  }
}

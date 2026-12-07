import { Injectable, inject, signal } from '@angular/core';
import { PlanCommentaryStore } from '../../data-access/plan-commentary.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanPageFocus } from './plan-page-focus';
import { PlanRisksFlow } from './plan-risks-flow';

/**
 * What the Plan tab does with the Suggestions region: applying one (the API pins its tasks and
 * saves a new version), asking for the commentary again, and the sheet that holds the region below
 * 600px. Provided by the Plan tab page.
 */
@Injectable()
export class PlanSuggestionsFlow {
  private readonly planning = inject(PlanningRunStore);
  private readonly plan = inject(PlanStore);
  private readonly commentary = inject(PlanCommentaryStore);
  private readonly riskFlow = inject(PlanRisksFlow);
  private readonly focus = inject(PlanPageFocus);
  private readonly sheet = signal(false);

  readonly sheetOpen = this.sheet.asReadonly();

  openSheet(): void {
    this.riskFlow.closeSheet();
    this.sheet.set(true);
  }

  closeSheet(): void {
    this.sheet.set(false);
  }

  async apply(suggestionId: string): Promise<void> {
    this.planning.dismissError();
    const taskIds = this.commentary
      .suggestionViews()
      .find((view) => view.id === suggestionId)?.taskIds;
    const outcome = await this.plan.applySuggestion(suggestionId, taskIds ?? []);
    this.focus.afterWrite(outcome, () => {
      this.focus.commentary();
    });
  }

  retry(projectId: string): Promise<void> {
    this.focus.beforeCommentaryRetry();
    return this.commentary.retry(projectId);
  }
}

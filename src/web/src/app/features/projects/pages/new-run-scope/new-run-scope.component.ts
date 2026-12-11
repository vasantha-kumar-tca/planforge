import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  output,
  signal,
} from '@angular/core';
import { PlanningScopeDialogComponent } from '../../components/planning-scope-dialog/planning-scope-dialog.component';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { type StartPlanningRunRequest } from '../../models/planning.model';

/**
 * The scope question a finished or failed run asks before a new run: the page calls `open()`, the
 * dialog starts from the scope of the latest run, and nothing is sent until the user confirms.
 * It reports `started` once the dialog is gone, whether the API accepted the run or refused it
 * outside the dialog; a refusal the dialog can show keeps it open.
 */
@Component({
  selector: 'rm-new-run-scope',
  imports: [PlanningScopeDialogComponent],
  template: `
    @if (isOpen()) {
      <rm-planning-scope-dialog
        [teams]="scope.teams()"
        [teamsState]="scope.teamsState()"
        [initialScope]="previousScope()"
        [busy]="planning.busy() === 'starting'"
        [error]="planning.startErrorInDialog() ? planning.error() : null"
        (start)="start($event)"
        (cancelled)="close()"
        (retryTeams)="scope.loadTeams()"
      />
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewRunScopeComponent {
  /** Emitted after a start was sent and the dialog closed. */
  readonly started = output();

  protected readonly planning = inject(PlanningRunStore);
  protected readonly scope = inject(PlanningScopeStore);
  protected readonly isOpen = signal(false);
  protected readonly previousScope = computed(() => this.planning.run()?.scope ?? null);

  open(): void {
    this.planning.dismissError();
    this.isOpen.set(true);
    void this.scope.loadTeams();
  }

  protected close(): void {
    this.isOpen.set(false);
    this.planning.dismissError();
  }

  protected async start(request: StartPlanningRunRequest): Promise<void> {
    await this.planning.startRun(request);
    if (!this.planning.startErrorInDialog()) {
      this.isOpen.set(false);
      this.started.emit();
    }
  }
}

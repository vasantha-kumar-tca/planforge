import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { nextUniqueId } from '../../../../shared/ui/unique-id';

/** The empty state of planning: no run yet, with the one action that starts it. */
@Component({
  selector: 'rm-planning-start-panel',
  imports: [Button, EmptyState],
  templateUrl: './planning-start-panel.component.html',
  styleUrl: './planning-start-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanningStartPanelComponent {
  readonly hasReadyDocuments = input.required<boolean>();
  readonly busy = input(false);
  /** Why the last start failed, shown where the button is. */
  readonly error = input<string | null>(null);
  readonly startRequested = output();

  protected readonly hintId = nextUniqueId('rm-planning-hint');
  protected readonly errorId = nextUniqueId('rm-planning-error');
  /** The button is described by whichever of the start error and the document hint is shown. */
  protected readonly describedBy = computed(() => {
    const ids = [
      this.error() === null ? null : this.errorId,
      this.hasReadyDocuments() ? null : this.hintId,
    ].filter((id) => id !== null);
    return ids.length === 0 ? null : ids.join(' ');
  });
}

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { clarificationCopyFor } from '../../data-access/planning-messages';
import { type PlanningClarification } from '../../models/planning.model';

/**
 * Why planning stopped before it began. The words around the server's summary and questions
 * follow the clarification reason; the summary and questions are shown as plain text.
 */
@Component({
  selector: 'rm-clarification-panel',
  templateUrl: './clarification-panel.component.html',
  styleUrl: './clarification-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClarificationPanelComponent {
  readonly clarification = input.required<PlanningClarification>();
  protected readonly copy = computed(() => clarificationCopyFor(this.clarification().reason));
}

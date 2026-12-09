import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { type PlanningClarification } from '../../models/planning.model';

/**
 * Why planning stopped before it began: the documents do not yet describe something to build.
 * Shows the model's summary and its questions as plain text, then what to do next.
 */
@Component({
  selector: 'rm-clarification-panel',
  templateUrl: './clarification-panel.component.html',
  styleUrl: './clarification-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClarificationPanelComponent {
  readonly clarification = input.required<PlanningClarification>();
}

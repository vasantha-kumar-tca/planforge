import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type ExternalCall } from '../../models/planning.model';
import { externalCallIcon, externalCallText } from './external-call-line';

/**
 * The calls an agent makes to an external tool while its stage runs, one line per call. Nothing is
 * drawn when there are none. It is not a live region: the store announces only refused calls.
 */
@Component({
  selector: 'rm-external-call-lines',
  imports: [Icon],
  templateUrl: './external-call-lines.component.html',
  styleUrl: './external-call-lines.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExternalCallLinesComponent {
  readonly calls = input.required<readonly ExternalCall[]>();

  protected readonly lines = computed(() =>
    this.calls().map((call) => ({
      key: call.agentName + String(call.callNumber),
      refused: call.status === 'Refused',
      icon: externalCallIcon(call),
      text: externalCallText(call),
    })),
  );
}

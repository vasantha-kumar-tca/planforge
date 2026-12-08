import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { Icon } from '../../../../shared/ui/icon/icon';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { StatusChip, type StatusTone } from '../../../../shared/ui/status-chip/status-chip';
import {
  type ExternalToolServerStatus,
  type ExternalToolsStatusResponse,
} from '../../models/external-tools.model';

const CHIP_TONE: Readonly<Record<ExternalToolServerStatus, StatusTone>> = {
  Reachable: 'success',
  Unreachable: 'danger',
  Pending: 'neutral',
};

const CHIP_LABEL: Readonly<Record<ExternalToolServerStatus, string>> = {
  Reachable: 'Reachable',
  Unreachable: 'Unreachable',
  Pending: 'Checking…',
};

/**
 * The External tools card of the Settings page: one block per server with whether it is on, whether
 * it answered at startup, which agent may call which tool, and the allowed tools the server does
 * not offer. Read only; it shows the host name and nothing else of the address.
 */
@Component({
  selector: 'rm-external-tools-card',
  imports: [DatePipe, EmptyState, ErrorState, Icon, LoadingState, StatusChip],
  templateUrl: './external-tools-card.component.html',
  styleUrl: './external-tools-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExternalToolsCardComponent {
  readonly status = input.required<ExternalToolsStatusResponse | null>();
  readonly loading = input.required<boolean>();
  readonly failed = input.required<boolean>();
  readonly retry = output();

  protected readonly tone = CHIP_TONE;
  protected readonly label = CHIP_LABEL;
}

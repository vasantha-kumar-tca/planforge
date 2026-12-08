import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { StatusChip, type StatusTone } from '../../../../shared/ui/status-chip/status-chip';
import {
  type LlmEndpointReachability,
  type LlmEndpointStatusResponse,
} from '../../models/llm-endpoints.model';

const CHIP_TONE: Readonly<Record<LlmEndpointReachability, StatusTone>> = {
  Reachable: 'success',
  Unreachable: 'danger',
  Pending: 'neutral',
};

const CHIP_LABEL: Readonly<Record<LlmEndpointReachability, string>> = {
  Reachable: 'Reachable',
  Unreachable: 'Unreachable',
  Pending: 'Checking…',
};

/** The Language model endpoints card of the Settings page: each model profile, its endpoint and whether it answered at startup. Read only. */
@Component({
  selector: 'rm-llm-endpoints-card',
  imports: [DatePipe, EmptyState, ErrorState, LoadingState, StatusChip],
  templateUrl: './llm-endpoints-card.component.html',
  styleUrl: './llm-endpoints-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LlmEndpointsCardComponent {
  readonly status = input.required<LlmEndpointStatusResponse | null>();
  readonly loading = input.required<boolean>();
  readonly failed = input.required<boolean>();
  readonly retry = output();

  protected readonly tone = CHIP_TONE;
  protected readonly label = CHIP_LABEL;
}

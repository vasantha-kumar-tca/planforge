import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

export type StatusTone = 'neutral' | 'gap' | 'success' | 'danger';

const ICON_FOR_TONE: Readonly<Record<StatusTone, IconName | null>> = {
  neutral: null,
  gap: 'warning',
  success: 'done',
  danger: 'warning',
};

/**
 * A status pill: a word, with an icon for every tone except neutral, so colour is never the only
 * signal. The `gap` tone is the coral Potential gap pill and replaces `PotentialGapBadge`.
 * Display only: not focusable.
 */
@Component({
  selector: 'rm-status-chip',
  imports: [Icon],
  templateUrl: './status-chip.html',
  styleUrl: './status-chip.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'tone()' },
})
export class StatusChip {
  /** The words of the status, for example "Potential gap". */
  readonly label = input.required<string>();
  readonly tone = input<StatusTone>('neutral');

  protected readonly icon = computed(() => ICON_FOR_TONE[this.tone()]);
}

import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** One choice of a segmented control: the value it reports and the words on the button. */
export interface SegmentedOption {
  readonly value: string;
  readonly label: string;
}

/**
 * A few exclusive choices as pill buttons, for views of the same data (for example "Breakdown" and
 * "Charts"). A group of buttons with `aria-pressed`, not an ARIA tab widget: each button is a Tab
 * stop and the pressed one is the current choice. It reports the choice; the owner changes `value`.
 */
@Component({
  selector: 'rm-segmented-control',
  templateUrl: './segmented-control.html',
  styleUrl: './segmented-control.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SegmentedControl {
  /** Names the group, for example "Plan view". */
  readonly label = input.required<string>();
  readonly options = input.required<readonly SegmentedOption[]>();
  readonly value = input.required<string>();
  readonly changed = output<string>();
}

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** A determinate progress bar: a native `<progress>` with an accessible name. */
@Component({
  selector: 'rm-progress-bar',
  templateUrl: './progress-bar.html',
  styleUrl: './progress-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProgressBar {
  /** How far along, from 0 to `max`. */
  readonly value = input.required<number>();
  /** The value that means done: 100 for a percentage, or a total such as a chunk count. */
  readonly max = input(100);
  /** The accessible name, for example "Upload progress for plan.md". */
  readonly label = input.required<string>();

  protected readonly clamped = computed(() => Math.min(this.max(), Math.max(0, this.value())));
}

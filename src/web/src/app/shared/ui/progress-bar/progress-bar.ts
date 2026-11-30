import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** A determinate progress bar: a native `<progress>` with an accessible name. */
@Component({
  selector: 'rm-progress-bar',
  templateUrl: './progress-bar.html',
  styleUrl: './progress-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProgressBar {
  /** Whole percent, 0 to 100. */
  readonly value = input.required<number>();
  /** The accessible name, for example "Upload progress for plan.md". */
  readonly label = input.required<string>();

  protected readonly clamped = computed(() => Math.min(100, Math.max(0, this.value())));
}

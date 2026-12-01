import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Placeholder rows at the table row height while a list loads. The bars are decorative; one
 * visually hidden status line tells assistive technology what is loading. The pulse stops when
 * the user prefers reduced motion.
 */
@Component({
  selector: 'rm-skeleton-rows',
  templateUrl: './skeleton-rows.html',
  styleUrl: './skeleton-rows.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkeletonRows {
  readonly count = input(5);
  /** What is loading, read out by screen readers, for example "Loading projects". */
  readonly label = input('Loading');

  protected readonly rows = computed(() =>
    Array.from({ length: this.count() }, (_, index) => index),
  );
}

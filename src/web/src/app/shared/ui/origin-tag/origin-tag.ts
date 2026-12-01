import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Where a technology choice came from. Mirrors the API's `OriginTag`. */
export type OriginTag = 'Mandated' | 'Preferred' | 'PoolAligned' | 'Recommended';

const ORIGIN_TEXT: Readonly<Record<OriginTag, string>> = {
  Mandated: 'Mandated',
  Preferred: 'Preferred',
  PoolAligned: 'Pool-Aligned',
  Recommended: 'Recommended',
};

/** The reader-facing text of an origin, for example "Pool-Aligned". */
export function originText(origin: OriginTag): string {
  return ORIGIN_TEXT[origin];
}

/**
 * A small chip that names the origin of a technology choice. The text carries the meaning; the
 * icon only repeats it in colour and is hidden from screen readers. Display only: not focusable.
 */
@Component({
  selector: 'rm-origin-tag',
  templateUrl: './origin-tag.html',
  styleUrl: './origin-tag.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OriginTagChip {
  readonly origin = input.required<OriginTag>();

  protected readonly text = computed(() => originText(this.origin()));
}

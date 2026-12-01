import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A small badge for a technology that nobody in the pool knows yet. The text says it; the warning
 * icon repeats it and is hidden from screen readers. Show it only when the API says there is a
 * potential gap. Display only: not focusable.
 */
@Component({
  selector: 'rm-potential-gap-badge',
  templateUrl: './potential-gap-badge.html',
  styleUrl: './potential-gap-badge.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PotentialGapBadge {
  /** The words next to the icon; the default is the one the design system names. */
  readonly label = input('Potential gap');
}

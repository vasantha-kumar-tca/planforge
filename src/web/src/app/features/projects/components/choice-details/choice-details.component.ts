import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  input,
  viewChild,
} from '@angular/core';
import { originText } from '../../../../shared/ui/origin-tag/origin-tag';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import { SourceLinksComponent } from '../source-links/source-links.component';

const NO_EVIDENCE = 'No quote from the documents for this choice.';

/**
 * The body of the details panel for one blueprint choice: the facts, why it was proposed and the
 * quotes from the documents. It only displays; the actions live in the panel footer. A pending
 * swap is shown instead of the proposal, because the API recalculates holders and gaps only
 * after approval.
 */
@Component({
  selector: 'rm-choice-details',
  imports: [SourceLinksComponent],
  templateUrl: './choice-details.component.html',
  styleUrl: './choice-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChoiceDetailsComponent {
  readonly choice = input.required<TechChoice>();
  /** The pending swap of this layer, or null. */
  readonly swap = input<ChoiceSwap | null>(null);

  protected readonly noEvidenceText = NO_EVIDENCE;
  protected readonly isSwapped = computed(() => this.swap() !== null);
  protected readonly technology = computed(
    () => this.swap()?.technology ?? this.choice().technology,
  );
  protected readonly skillName = computed(() => this.swap()?.skillName ?? this.choice().skillName);
  protected readonly source = computed(() =>
    this.isSwapped() ? 'Your choice' : originText(this.choice().origin),
  );
  protected readonly holders = computed(() =>
    this.isSwapped() ? 'Known after approval' : String(this.choice().poolHolderCount),
  );
  protected readonly status = computed(() => {
    if (this.isSwapped()) {
      return 'Swap pending';
    }
    return this.choice().potentialGap ? 'Potential gap' : 'Covered by the pool';
  });
  /** What the choice replaced: the pending swap's target, or the swap the API applied. */
  protected readonly replacedText = computed(() => {
    const replaced = this.swap() === null ? this.choice().replaces : this.proposal();
    if (replaced === null) {
      return null;
    }
    const confirmed = replaced.mandatedSwapConfirmed ? ' Mandated swap confirmed.' : '';
    return `Replaces ${replaced.technology} (${originText(replaced.origin)}).${confirmed}`;
  });

  private readonly proposal = computed(() => {
    const { technology, origin } = this.choice();
    return { technology, origin, mandatedSwapConfirmed: false };
  });
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}

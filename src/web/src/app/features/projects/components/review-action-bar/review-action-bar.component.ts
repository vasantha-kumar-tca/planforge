import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { reviewProgressText } from '../../data-access/planning-messages';

/**
 * The bottom bar of the blueprint review: how far the review is, Give feedback and Approve. The meter
 * is decoration; the text carries the numbers. What the buttons do is the page's decision (open
 * items may need a confirmation), so they only ask.
 */
@Component({
  selector: 'rm-review-action-bar',
  imports: [Button],
  templateUrl: './review-action-bar.component.html',
  styleUrl: './review-action-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewActionBarComponent {
  readonly reviewedCount = input.required<number>();
  readonly total = input.required<number>();
  readonly swapCount = input(0);
  readonly busy = input(false);
  readonly busyLabel = input('Approving…');
  readonly approve = output();
  readonly discuss = output();

  protected readonly progressText = computed(() =>
    reviewProgressText(this.reviewedCount(), this.total(), this.swapCount()),
  );
  protected readonly percent = computed(() =>
    this.total() === 0 ? 0 : Math.round((this.reviewedCount() / this.total()) * 100),
  );

  private readonly approveButton = viewChild.required<string, ElementRef<HTMLButtonElement>>(
    'approveButton',
    {
      read: ElementRef,
    },
  );

  focusApprove(): void {
    this.approveButton().nativeElement.focus();
  }
}

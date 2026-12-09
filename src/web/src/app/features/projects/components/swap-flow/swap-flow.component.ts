import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { type SwapChatView } from '../../data-access/swap-suggestions.store';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import {
  SwapChoiceDialogComponent,
  type SwapDraft,
} from '../swap-choice-dialog/swap-choice-dialog.component';

/**
 * Swapping one choice, from the question to the answer: the dialog asks for the technology and
 * skill, and replacing a Mandated technology needs a second, explicit confirmation. It hands the
 * finished swap back or says it was cancelled; the page decides what a swap does. Rendered only
 * while a swap is being made.
 */
@Component({
  selector: 'rm-swap-flow',
  imports: [ConfirmDialog, SwapChoiceDialogComponent],
  templateUrl: './swap-flow.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SwapFlowComponent {
  /** The proposed choice that is being replaced. */
  readonly choice = input.required<TechChoice>();
  /** The pending swap of this layer when the user edits it; null for a first swap. */
  readonly pending = input<ChoiceSwap | null>(null);
  /** The suggestion conversation, passed to the dialog. */
  readonly chat = input.required<SwapChatView>();
  readonly swapped = output<ChoiceSwap>();
  readonly suggestionsAsked = output<string>();
  readonly suggestionsRetried = output();
  readonly cancelled = output();

  /** The draft that waits for the answer to the Mandated question; null while the form is open. */
  protected readonly confirming = signal<SwapDraft | null>(null);
  protected readonly confirmHeading = computed(
    () => `Replace Mandated technology ${this.choice().technology}?`,
  );
  protected readonly confirmMessage = computed(
    () =>
      `Your requirements mandate ${this.choice().technology}. If you approve, the blueprint uses ${this.confirming()?.technology ?? ''} instead, and this is recorded as a replaced Mandated choice.`,
  );

  protected save(draft: SwapDraft): void {
    if (this.choice().origin === 'Mandated') {
      this.confirming.set(draft);
    } else {
      this.swapped.emit({ ...draft, mandatedSwapConfirmed: false });
    }
  }

  protected confirm(): void {
    const draft = this.confirming();
    if (draft !== null) {
      this.swapped.emit({ ...draft, mandatedSwapConfirmed: true });
    }
  }
}

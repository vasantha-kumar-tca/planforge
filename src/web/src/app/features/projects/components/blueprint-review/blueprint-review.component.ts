import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import { BlueprintChoiceComponent } from '../blueprint-choice/blueprint-choice.component';
import {
  SwapChoiceDialogComponent,
  type SwapDraft,
} from '../swap-choice-dialog/swap-choice-dialog.component';

/**
 * Checkpoint 1: the proposed choices, the swaps made so far and the one Approve action. The
 * swaps stay with the owner until Approve; this component only asks for them (a Mandated
 * choice needs an explicit confirmation first) and says where focus goes afterwards.
 */
@Component({
  selector: 'rm-blueprint-review',
  imports: [BlueprintChoiceComponent, Button, ConfirmDialog, SwapChoiceDialogComponent],
  templateUrl: './blueprint-review.component.html',
  styleUrl: './blueprint-review.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintReviewComponent {
  readonly choices = input.required<readonly TechChoice[]>();
  readonly swaps = input<readonly ChoiceSwap[]>([]);
  /** Approval is in flight. */
  readonly busy = input(false);
  readonly error = input<string | null>(null);
  /** The API said the blueprint changed: offer Refresh blueprint. */
  readonly needsRefresh = input(false);
  readonly swapAdded = output<ChoiceSwap>();
  readonly swapUndone = output<string>();
  readonly approveRequested = output();
  readonly refreshRequested = output();

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  protected readonly swappingLayer = signal<string | null>(null);
  protected readonly pendingConfirm = signal<SwapDraft | null>(null);

  protected readonly swappingChoice = computed(() => this.choiceOf(this.swappingLayer()));
  protected readonly confirmingChoice = computed(() =>
    this.choiceOf(this.pendingConfirm()?.layer ?? null),
  );
  protected readonly swapByLayer = computed(
    () => new Map(this.swaps().map((swap) => [swap.layer, swap] as const)),
  );
  protected readonly swapCount = computed(() => this.swaps().length);
  protected readonly swapsText = computed(
    () => `${String(this.swapCount())} ${this.swapCount() === 1 ? 'swap' : 'swaps'} pending`,
  );
  protected readonly confirmHeading = computed(
    () => `Replace Mandated technology ${this.confirmingChoice()?.technology ?? ''}?`,
  );
  protected readonly confirmMessage = computed(() => {
    const mandated = this.confirmingChoice()?.technology ?? '';
    const replacement = this.pendingConfirm()?.technology ?? '';
    return `Your requirements mandate ${mandated}. If you approve, the blueprint uses ${replacement} instead, and this is recorded as a replaced Mandated choice.`;
  });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }

  protected openSwap(layer: string): void {
    this.swappingLayer.set(layer);
  }

  protected saveSwap(draft: SwapDraft): void {
    this.swappingLayer.set(null);
    if (this.choiceOf(draft.layer)?.origin === 'Mandated') {
      this.pendingConfirm.set(draft);
      return;
    }
    this.swapAdded.emit({ ...draft, mandatedSwapConfirmed: false });
    this.returnFocusTo(draft.layer);
  }

  protected cancelSwap(): void {
    const layer = this.swappingLayer();
    this.swappingLayer.set(null);
    this.returnFocusTo(layer);
  }

  protected confirmMandatedSwap(): void {
    const draft = this.pendingConfirm();
    this.pendingConfirm.set(null);
    if (draft !== null) {
      this.swapAdded.emit({ ...draft, mandatedSwapConfirmed: true });
      this.returnFocusTo(draft.layer);
    }
  }

  protected cancelMandatedSwap(): void {
    const draft = this.pendingConfirm();
    this.pendingConfirm.set(null);
    this.returnFocusTo(draft?.layer ?? null);
  }

  protected undoSwap(layer: string): void {
    this.swapUndone.emit(layer);
    this.returnFocusTo(layer);
  }

  private choiceOf(layer: string | null): TechChoice | null {
    return this.choices().find((choice) => choice.layer === layer) ?? null;
  }

  /** Puts focus on the layer's first button once the row has been redrawn. */
  private returnFocusTo(layer: string | null): void {
    if (layer === null) {
      return;
    }
    afterNextRender(
      () => {
        const row = Array.from(this.host.nativeElement.querySelectorAll('li[data-layer]')).find(
          (candidate) => candidate.getAttribute('data-layer') === layer,
        );
        row?.querySelector<HTMLElement>('[data-primary-action]')?.focus();
      },
      { injector: this.injector },
    );
  }
}

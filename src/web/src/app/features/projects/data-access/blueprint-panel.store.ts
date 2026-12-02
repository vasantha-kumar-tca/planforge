import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { WIDE_PANEL_QUERY, matchesMedia } from '../../../shared/ui/media-query';
import { type ChoiceSwap, type TechChoice } from '../models/planning.model';
import { BlueprintReviewStore } from './blueprint-review.store';

/**
 * What the user is looking at on the Blueprint tab: the choice open in the details panel, the
 * choice being swapped and whether the approval question is open. It lives with the tab page and
 * starts again whenever another blueprint arrives, closing the swap and the question as well. The decisions themselves stay in
 * `BlueprintReviewStore`.
 */
@Injectable()
export class BlueprintPanelStore {
  private readonly blueprint = inject(BlueprintReviewStore);
  private readonly isWide = matchesMedia(WIDE_PANEL_QUERY);

  private readonly selection = signal<string | null>(null);
  private readonly swapping = signal<string | null>(null);
  private readonly confirming = signal(false);

  readonly selectedLayer = this.selection.asReadonly();
  readonly selectedChoice = computed(() => this.choiceOf(this.selectedLayer()));
  readonly selectedSwap = computed(() => this.swapOf(this.selectedLayer()));
  readonly selectedReviewed = computed(() => {
    const layer = this.selectedLayer();
    return layer !== null && this.blueprint.reviewedLayers().includes(layer);
  });
  readonly swappingLayer = this.swapping.asReadonly();
  readonly swappingChoice = computed(() => this.choiceOf(this.swapping()));
  readonly swappingPending = computed(() => this.swapOf(this.swapping()));
  readonly confirmingApproval = this.confirming.asReadonly();

  constructor() {
    // Another blueprint starts the review again: a wide screen opens the first gap, once, so
    // swapping that gap later does not move the panel to another row.
    effect(() => {
      this.blueprint.blueprint();
      untracked(() => {
        this.selection.set(
          this.isWide() ? (this.blueprint.openItems().gaps.at(0)?.layer ?? null) : null,
        );
        this.swapping.set(null);
        this.confirming.set(false);
      });
    });
  }

  select(layer: string): void {
    this.selection.set(layer);
  }

  close(): void {
    this.selection.set(null);
  }

  startSwap(layer: string): void {
    this.swapping.set(layer);
  }

  endSwap(): void {
    this.swapping.set(null);
  }

  askApproval(): void {
    this.confirming.set(true);
  }

  dismissApproval(): void {
    this.confirming.set(false);
  }

  private choiceOf(layer: string | null): TechChoice | null {
    return this.blueprint.blueprint()?.choices.find((choice) => choice.layer === layer) ?? null;
  }

  private swapOf(layer: string | null): ChoiceSwap | null {
    return this.blueprint.swaps().find((swap) => swap.layer === layer) ?? null;
  }
}

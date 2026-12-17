import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { type ChoiceSwap, type TechChoice } from '../models/planning.model';
import { BlueprintReviewStore } from './blueprint-review.store';

/**
 * What the user is looking at on the Blueprint tab: the choice open in the details dialog, the
 * choice being swapped and whether the approval question is open. It lives with the tab page and
 * starts again whenever another blueprint arrives, closing the dialog, the swap and the question as
 * well. The decisions themselves stay in `BlueprintReviewStore`.
 */
@Injectable()
export class BlueprintPanelStore {
  private readonly blueprint = inject(BlueprintReviewStore);

  private readonly selection = signal<string | null>(null);
  private readonly highlighted = signal<string | null>(null);
  private readonly swapping = signal<string | null>(null);
  private readonly confirming = signal(false);

  readonly selectedLayer = this.selection.asReadonly();
  readonly selectedChoice = computed(() => this.choiceOf(this.selectedLayer()));
  readonly selectedSwap = computed(() => this.swapOf(this.selectedLayer()));
  readonly selectedReviewed = computed(() => {
    const layer = this.selectedLayer();
    return layer !== null && this.blueprint.reviewedLayers().includes(layer);
  });
  /** The layer picked from the diagram: its row is marked, the details dialog stays closed. */
  readonly highlightedLayer = this.highlighted.asReadonly();
  readonly swappingLayer = this.swapping.asReadonly();
  readonly swappingChoice = computed(() => this.choiceOf(this.swapping()));
  readonly swappingPending = computed(() => this.swapOf(this.swapping()));
  readonly confirmingApproval = this.confirming.asReadonly();

  constructor() {
    // Another blueprint starts the review again: the dialog opens only when a row is chosen.
    effect(() => {
      this.blueprint.blueprint();
      untracked(() => {
        this.highlighted.set(null);
        this.selection.set(null);
        this.swapping.set(null);
        this.confirming.set(false);
      });
    });
  }

  select(layer: string): void {
    this.highlighted.set(null);
    this.selection.set(layer);
  }

  highlight(layer: string): void {
    this.highlighted.set(layer);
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

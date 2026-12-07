import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import { ChoiceDetailsComponent } from '../choice-details/choice-details.component';
import { ChoiceDetailsFooterComponent } from '../choice-details-footer/choice-details-footer.component';

/**
 * The Blueprint tab's modal for one technology choice (docs/ux/planning-run.md, "Technology
 * details"). It shows the choice with its evidence, and — while the review is open — the reviewed
 * checkbox and the swap button. It owns no state: the page decides what is open and what a button
 * press does. Focus goes to the choice's layer heading on open and whenever the open choice changes.
 */
@Component({
  selector: 'rm-blueprint-choice-dialog',
  imports: [ChoiceDetailsComponent, ChoiceDetailsFooterComponent, Dialog],
  templateUrl: './blueprint-choice-dialog.component.html',
  styleUrl: './blueprint-choice-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintChoiceDialogComponent {
  readonly open = input(false);
  /** The choice to show; null while closing, or when the layer is gone. */
  readonly choice = input<TechChoice | null>(null);
  /** The pending swap of this layer, or null. */
  readonly swap = input<ChoiceSwap | null>(null);
  readonly reviewed = input(false);
  /** The blueprint is approved: no review actions are shown. */
  readonly readOnly = input(false);
  /** A decision is being applied: the actions stay but cannot be used. */
  readonly disabled = input(false);

  readonly closed = output();
  readonly toggleReviewed = output<string>();
  readonly swapRequested = output<string>();

  protected readonly heading = computed(() => this.choice()?.layer ?? 'Technology details');

  private readonly details = viewChild(ChoiceDetailsComponent);
  private readonly injector = inject(Injector);

  /** The layer of the last render while open; null while closed, so a fresh open focuses its own heading. */
  private shownLayer: string | null = null;

  constructor() {
    // The open choice changed (a row was opened, or the user moved inside the dialog): focus the
    // layer heading so a screen reader reads what the dialog is about.
    effect(() => {
      const layer = this.choice()?.layer ?? null;
      const open = this.open();
      untracked(() => {
        const firstOpen = open && this.shownLayer === null && layer !== null;
        const moved = open && this.shownLayer !== null && this.shownLayer !== layer;
        this.shownLayer = open ? layer : null;
        if (firstOpen || moved) {
          afterNextRender(
            () => {
              this.details()?.focusHeading();
            },
            { injector: this.injector },
          );
        }
      });
    });
  }
}

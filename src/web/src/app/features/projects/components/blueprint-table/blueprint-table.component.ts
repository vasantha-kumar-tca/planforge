import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { IconButton } from '../../../../shared/ui/icon-button/icon-button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { originText } from '../../../../shared/ui/origin-tag/origin-tag';
import {
  OverflowMenu,
  type OverflowMenuItem,
} from '../../../../shared/ui/overflow-menu/overflow-menu';
import { StatusChip, type StatusTone } from '../../../../shared/ui/status-chip/status-chip';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';

interface BlueprintRow {
  readonly layer: string;
  readonly technology: string;
  readonly source: string;
  /** "–" for a swapped row: the API recalculates the holders after approval. */
  readonly holders: string;
  readonly why: string;
  /** "1 doc page cited", "N doc pages cited", or "" when the choice cites none. */
  readonly docsLabel: string;
  readonly reviewed: boolean;
  readonly chip: { readonly label: string; readonly tone: StatusTone } | null;
  readonly isSwapped: boolean;
  readonly reviewLabel: string;
  readonly swapLabel: string;
  readonly swapIcon: 'swap' | 'pencil';
  readonly moreLabel: string;
  readonly menu: readonly OverflowMenuItem[];
}

function docsLabelOf(count: number): string {
  if (count === 0) {
    return '';
  }
  return count === 1 ? '1 doc page cited' : `${String(count)} doc pages cited`;
}

function chipOf(choice: TechChoice, isSwapped: boolean): BlueprintRow['chip'] {
  if (isSwapped) {
    return { label: 'Swap pending', tone: 'neutral' };
  }
  return choice.potentialGap ? { label: 'Potential gap', tone: 'gap' } : null;
}

function menuOf(isSwapped: boolean, reviewed: boolean): OverflowMenuItem[] {
  const menu: OverflowMenuItem[] = [
    { id: 'open', label: 'Open details' },
    { id: 'swap', label: isSwapped ? 'Edit swap' : 'Swap technology' },
    { id: 'review', label: reviewed ? 'Mark as not reviewed' : 'Mark as reviewed' },
  ];
  return isSwapped ? [...menu, { id: 'undo', label: 'Undo swap' }] : menu;
}

function toRow(choice: TechChoice, swap: ChoiceSwap | undefined, reviewed: boolean): BlueprintRow {
  const isSwapped = swap !== undefined;
  return {
    layer: choice.layer,
    technology: swap?.technology ?? choice.technology,
    source: isSwapped ? 'Your choice' : originText(choice.origin),
    holders: isSwapped ? '–' : String(choice.poolHolderCount),
    why: choice.rationale,
    docsLabel: docsLabelOf(choice.references.length),
    reviewed,
    chip: chipOf(choice, isSwapped),
    isSwapped,
    reviewLabel: `Reviewed: ${choice.layer}`,
    swapLabel: isSwapped ? `Edit swap for ${choice.layer}` : `Swap ${choice.layer}`,
    swapIcon: isSwapped ? 'pencil' : 'swap',
    moreLabel: `More actions for ${choice.layer}`,
    menu: menuOf(isSwapped, reviewed),
  };
}

/**
 * The blueprint choices as a table: Reviewed, Layer, Technology (the row's one button, with the
 * status chip after the name), Source, Holders, Why and the row actions. It shows what it is
 * given and asks for things by layer; it decides nothing. Read-only (an approved blueprint) hides the
 * checkboxes and actions; disabled (a decision being applied) keeps them in place, so the layout
 * does not move, and the marks stay readable.
 *
 * Below 600px a table cannot reflow, so each row becomes a grid and the cells carry explicit
 * table roles to keep the semantics.
 */
@Component({
  selector: 'rm-blueprint-table',
  imports: [Icon, IconButton, OverflowMenu, StatusChip],
  templateUrl: './blueprint-table.component.html',
  styleUrl: './blueprint-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintTableComponent {
  readonly choices = input.required<readonly TechChoice[]>();
  /** The layers marked as reviewed. */
  readonly reviewed = input<readonly string[]>([]);
  readonly swaps = input<readonly ChoiceSwap[]>([]);
  /** The layer whose details are open: its row is highlighted. */
  readonly selectedLayer = input<string | null>(null);
  /** The layer picked from the architecture diagram: its row is marked like the open one. */
  readonly highlightedLayer = input<string | null>(null);
  /** An approved blueprint: no checkboxes or row actions. */
  readonly readOnly = input(false);
  /** A decision is being applied: the controls stay in place but cannot be used. */
  readonly disabled = input(false);
  /** The id of the details panel, named by the open row's technology button in `aria-controls`. */
  readonly panelId = input<string | null>(null);
  readonly detailsRequested = output<string>();
  readonly toggleReviewed = output<string>();
  readonly swap = output<string>();
  readonly undoSwap = output<string>();

  protected readonly rows = computed(() => {
    const swapByLayer = new Map(this.swaps().map((swap) => [swap.layer, swap] as const));
    const reviewed = new Set(this.reviewed());
    return this.choices().map((choice) =>
      toRow(choice, swapByLayer.get(choice.layer), reviewed.has(choice.layer)),
    );
  });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Moves focus to the technology button of a layer's row. */
  focusTechnology(layer: string): void {
    this.technologyButton(layer)?.focus();
  }

  private technologyButton(layer: string): HTMLElement | undefined {
    const buttons = this.host.nativeElement.querySelectorAll<HTMLElement>('[data-technology]');
    return Array.from(buttons).find((button) => button.dataset['layer'] === layer);
  }

  /** Scrolls a layer's row into view and moves focus to its technology button. */
  revealRow(layer: string): void {
    const button = this.technologyButton(layer);
    const row = button?.closest('tr');
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    row?.scrollIntoView({ block: 'nearest', behavior: calm ? 'auto' : 'smooth' });
    button?.focus({ preventScroll: true });
  }

  protected onMenu(layer: string, id: string): void {
    switch (id) {
      case 'open':
        this.detailsRequested.emit(layer);
        break;
      case 'swap':
        this.swap.emit(layer);
        break;
      case 'review':
        this.toggleReviewed.emit(layer);
        break;
      case 'undo':
        this.undoSwap.emit(layer);
        break;
      default:
        break;
    }
  }
}

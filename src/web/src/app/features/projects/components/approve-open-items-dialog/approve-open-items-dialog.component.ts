import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { Icon, type IconName } from '../../../../shared/ui/icon/icon';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type OpenItems } from '../../data-access/blueprint-review.store';

/** How many unreviewed layers are named before the rest is counted. */
const NAMED_LAYER_LIMIT = 3;

interface OpenItemLine {
  readonly text: string;
  /** Marks the kinds that change the outcome: a potential gap and a swap. */
  readonly icon: IconName | null;
}

/**
 * Asks whether to approve while items are still open: potential gaps, choices not marked as
 * reviewed and swaps that will be applied. Rendered only while open. "Keep reviewing" is the
 * safe default and has initial focus.
 */
@Component({
  selector: 'rm-approve-open-items-dialog',
  imports: [Button, Dialog, Icon],
  templateUrl: './approve-open-items-dialog.component.html',
  styleUrl: './approve-open-items-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApproveOpenItemsDialogComponent {
  readonly items = input.required<OpenItems>();
  readonly keepReviewing = output();
  readonly approved = output();
  /** Escape: closes without choosing; focus returns to the Approve button. */
  readonly cancelled = output();

  protected readonly introId = nextUniqueId('rm-approve-intro');
  protected readonly lines = computed(() => {
    const { gaps, unreviewed, swaps } = this.items();
    const lines: OpenItemLine[] = gaps.map((choice) => ({
      text: `Potential gap: ${choice.layer}, ${choice.technology}`,
      icon: 'warning',
    }));
    if (unreviewed.length > 0) {
      lines.push({ text: unreviewedLine(unreviewed.map((choice) => choice.layer)), icon: null });
    }
    return [
      ...lines,
      ...swaps.map((swap) => ({
        text: `Swap will be applied: ${swap.layer}, ${swap.from} to ${swap.to}`,
        icon: 'swap' as const,
      })),
    ];
  });
}

function unreviewedLine(layers: readonly string[]): string {
  const named = layers.slice(0, NAMED_LAYER_LIMIT).join(', ');
  const rest = layers.length - NAMED_LAYER_LIMIT;
  const noun = layers.length === 1 ? 'technology' : 'technologies';
  const start = `${String(layers.length)} ${noun} not marked as reviewed: ${named}`;
  return rest > 0 ? `${start} and ${String(rest)} more` : start;
}

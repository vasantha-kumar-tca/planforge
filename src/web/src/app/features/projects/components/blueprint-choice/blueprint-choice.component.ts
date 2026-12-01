import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { OriginTagChip, originText } from '../../../../shared/ui/origin-tag/origin-tag';
import { PotentialGapBadge } from '../../../../shared/ui/potential-gap-badge/potential-gap-badge';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';

/**
 * One technology choice of the blueprint: what it is, where it came from, who in the pool holds
 * the skill and the evidence for it. While reviewing, the user can swap it; the swap is pending
 * until the blueprint is approved. Read-only after approval.
 */
@Component({
  selector: 'rm-blueprint-choice',
  imports: [Button, OriginTagChip, PotentialGapBadge],
  templateUrl: './blueprint-choice.component.html',
  styleUrl: './blueprint-choice.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintChoiceComponent {
  readonly choice = input.required<TechChoice>();
  /** The pending swap of this layer, if the user made one. */
  readonly swap = input<ChoiceSwap | null>(null);
  readonly readOnly = input(false);
  /** Approval is in flight: swapping is not available. */
  readonly busy = input(false);
  readonly swapRequested = output<string>();
  readonly swapUndone = output<string>();

  /** The swap that is still pending; an approved blueprint shows the settled choice instead. */
  protected readonly pendingSwap = computed(() => (this.readOnly() ? null : this.swap()));
  protected readonly headlineTechnology = computed(
    () => this.pendingSwap()?.technology ?? this.choice().technology,
  );
  protected readonly holders = computed(() => {
    const count = this.choice().poolHolderCount;
    return count === 0 ? 'No pool holders' : `Pool holders: ${String(count)}`;
  });
  protected readonly evidenceLabel = computed(
    () => `Evidence (${String(this.choice().evidence.length)})`,
  );
  protected readonly originName = computed(() => originText(this.choice().origin));
  protected readonly replacedText = computed(() => {
    const replaced = this.choice().replaces;
    return replaced === null
      ? null
      : `replaces ${replaced.technology} (${originText(replaced.origin)})`;
  });
}

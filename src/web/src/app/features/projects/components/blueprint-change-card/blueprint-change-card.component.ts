import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { OriginTagChip } from '../../../../shared/ui/origin-tag/origin-tag';
import {
  BLUEPRINT_CHAT_ACCEPTED_TEXT,
  BLUEPRINT_CHAT_GAP_TEXT,
  blueprintChatAcceptLabel,
  blueprintChatHoldersText,
  blueprintChatReplaceText,
  blueprintChatUndoLabel,
} from '../../data-access/blueprint-discussion-messages';
import { type ProposedBlueprintChange } from '../../models/planning.model';

/**
 * One change the assistant proposed for a layer. It shows what the API answered (holders, tag and
 * gap are the API's) and reports Accept or Undo; the page turns that into a pending swap. The
 * button stays one element, so focus stays on it when it switches between Accept and Undo.
 */
@Component({
  selector: 'rm-blueprint-change-card',
  imports: [Button, Icon, OriginTagChip],
  templateUrl: './blueprint-change-card.component.html',
  styleUrl: './blueprint-change-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintChangeCardComponent {
  readonly change = input.required<ProposedBlueprintChange>();
  /** The draft already holds this change as a swap. */
  readonly accepted = input(false);
  readonly acceptRequested = output();
  readonly undoRequested = output();

  protected readonly acceptedText = BLUEPRINT_CHAT_ACCEPTED_TEXT;
  protected readonly gapText = BLUEPRINT_CHAT_GAP_TEXT;
  protected readonly replaceText = computed(() =>
    blueprintChatReplaceText(this.change().currentTechnology, this.change().technology),
  );
  protected readonly holdersText = computed(() =>
    blueprintChatHoldersText(this.change().poolHolderCount),
  );
  protected readonly noHolders = computed(() => this.change().poolHolderCount === 0);
  protected readonly buttonLabel = computed(() => {
    const { technology, layer } = this.change();
    return this.accepted()
      ? blueprintChatUndoLabel(technology, layer)
      : blueprintChatAcceptLabel(technology, layer);
  });

  protected press(): void {
    if (this.accepted()) {
      this.undoRequested.emit();
    } else {
      this.acceptRequested.emit();
    }
  }
}

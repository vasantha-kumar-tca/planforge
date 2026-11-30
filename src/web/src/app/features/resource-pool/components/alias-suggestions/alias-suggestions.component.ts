import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import {
  type SuggestAlertCopy,
  confirmingLabel,
  rejectingLabel,
} from '../../data-access/skill-alias-messages';
import { type SkillAliasGroup } from '../../models/skill-alias.model';

export type SuggestionCardAction = 'confirm' | 'edit' | 'reject';

/** The card whose Confirm or Reject is in flight. */
export interface BusyCard {
  readonly groupId: string;
  readonly action: 'confirm' | 'reject';
}

interface SuggestionCard {
  readonly id: string;
  readonly name: string;
  readonly aliasLine: string;
  readonly error: string | null;
  readonly confirmBusy: boolean;
  readonly rejectBusy: boolean;
  readonly confirmLabel: string;
  readonly editLabel: string;
  readonly rejectLabel: string;
}

/**
 * The suggestions waiting for review, one card each, in the order given, with the alert for a
 * failed "Suggest aliases". It shows what it is given and reports Confirm, Edit and Reject by group
 * `id`; the API decides whether a group can be confirmed. While one card is busy the other buttons
 * ignore activation. The page can move focus into it.
 */
@Component({
  selector: 'rm-alias-suggestions',
  imports: [Button, ErrorState, FitPanel],
  templateUrl: './alias-suggestions.component.html',
  styleUrl: './alias-suggestions.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AliasSuggestionsComponent {
  /** The groups to review: the caller passes `Suggested` groups only. */
  readonly groups = input.required<readonly SkillAliasGroup[]>();
  /** Why the last "Suggest aliases" gave nothing, or null. */
  readonly suggestAlert = input<SuggestAlertCopy | null>(null);
  readonly busyCard = input<BusyCard | null>(null);
  /** The message to show under a card, by group id. */
  readonly cardErrors = input<Readonly<Record<string, string>>>({});
  readonly confirmRequested = output<string>();
  readonly editRequested = output<string>();
  readonly rejectRequested = output<string>();
  readonly retryRequested = output();
  readonly createRequested = output();

  protected readonly headingId = nextUniqueId('rm-suggestions-heading');
  protected readonly countLabel = computed(() => {
    const count = this.groups().length;
    return `${String(count)} ${count === 1 ? 'suggestion' : 'suggestions'}`;
  });
  protected readonly cards = computed<readonly SuggestionCard[]>(() => {
    const busy = this.busyCard();
    const errors = this.cardErrors();
    return this.groups().map((group) => {
      const confirmBusy = busy?.groupId === group.id && busy.action === 'confirm';
      const rejectBusy = busy?.groupId === group.id && busy.action === 'reject';
      return {
        id: group.id,
        name: group.canonicalName,
        aliasLine: `Same skill as: ${group.aliases.join(', ')}`,
        error: errors[group.id] ?? null,
        confirmBusy,
        rejectBusy,
        confirmLabel: confirmBusy
          ? confirmingLabel(group.canonicalName)
          : `Confirm alias group ${group.canonicalName}`,
        editLabel: `Edit alias group ${group.canonicalName}`,
        rejectLabel: rejectBusy
          ? rejectingLabel(group.canonicalName)
          : `Reject alias group ${group.canonicalName}`,
      };
    });
  });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  focusHeading(): void {
    this.heading().nativeElement.focus();
  }

  /** Moves focus to a card's button, found by group id. Returns false when the card is absent. */
  focusCardAction(groupId: string, action: SuggestionCardAction): boolean {
    const buttons = Array.from(
      this.host.nativeElement.querySelectorAll<HTMLButtonElement>('button[data-action]'),
    );
    const match = buttons.find(
      (button) => button.dataset['groupId'] === groupId && button.dataset['action'] === action,
    );
    match?.focus();
    return match !== undefined;
  }

  protected confirm(groupId: string): void {
    this.whenIdle(() => {
      this.confirmRequested.emit(groupId);
    });
  }

  protected edit(groupId: string): void {
    this.whenIdle(() => {
      this.editRequested.emit(groupId);
    });
  }

  protected reject(groupId: string): void {
    this.whenIdle(() => {
      this.rejectRequested.emit(groupId);
    });
  }

  protected answerAlert(alert: SuggestAlertCopy): void {
    if (alert.action === 'create') {
      this.createRequested.emit();
    } else {
      this.retryRequested.emit();
    }
  }

  private whenIdle(action: () => void): void {
    if (this.busyCard() === null) {
      action();
    }
  }
}

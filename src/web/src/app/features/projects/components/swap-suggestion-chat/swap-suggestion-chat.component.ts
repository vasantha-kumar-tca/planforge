import {
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  type ElementRef,
  input,
  linkedSignal,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type SwapChatEntry, type SwapChatView } from '../../data-access/swap-suggestions.store';
import {
  SWAP_CHAT_ASKED_FOR_ALTERNATIVES,
  SWAP_CHAT_ASKING_LABEL,
  SWAP_CHAT_EMPTY_TEXT,
  SWAP_CHAT_HEADING,
  SWAP_CHAT_LIMIT_TEXT,
  SWAP_CHAT_MESSAGE_HINT,
  SWAP_CHAT_MESSAGE_LABEL,
  SWAP_CHAT_NO_USABLE_TEXT,
  SWAP_CHAT_PRIVACY_NOTE,
  swapChatHoldersText,
  swapChatPickedAnnouncement,
  swapChatReadyAnnouncement,
  swapChatReplyHeading,
  swapChatTurnsNote,
} from '../../data-access/swap-suggestion-messages';
import { type SwapSuggestion } from '../../models/planning.model';

/** One announcement of the live region; a new key makes a repeated text be read again. */
interface Announcement {
  readonly key: number;
  readonly text: string;
}

interface SuggestionCard {
  readonly suggestion: SwapSuggestion;
  readonly holders: string;
  /** True when nobody in the pool holds the skill; the card can still be picked. */
  readonly noHolders: boolean;
  readonly inUse: boolean;
  readonly pickLabel: string;
}

type ChatRow =
  | { readonly id: number; readonly kind: 'user'; readonly text: string }
  | {
      readonly id: number;
      readonly kind: 'reply';
      readonly heading: string;
      readonly cards: readonly SuggestionCard[];
    }
  | {
      readonly id: number;
      readonly kind: 'error';
      readonly message: string;
      readonly canRetry: boolean;
    };

/**
 * The suggestion conversation of the swap dialog: what was asked, the suggestions with the people
 * who hold each skill, and the box for the next message. It shows what the API answered and counts
 * nothing; picking a suggestion is reported, the dialog fills its own fields. The box is its own
 * form, so Enter there never saves the swap.
 */
@Component({
  selector: 'rm-swap-suggestion-chat',
  imports: [Button, Icon, TextField],
  templateUrl: './swap-suggestion-chat.component.html',
  styleUrl: './swap-suggestion-chat.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SwapSuggestionChatComponent {
  readonly chat = input.required<SwapChatView>();
  /** The suggestion whose values are in the dialog's fields now, if any; matched by identity. */
  readonly pickedSuggestion = input<SwapSuggestion | null>(null);
  readonly asked = output<string>();
  readonly retried = output();
  readonly picked = output<SwapSuggestion>();

  protected readonly heading = SWAP_CHAT_HEADING;
  protected readonly privacyNote = SWAP_CHAT_PRIVACY_NOTE;
  protected readonly emptyText = SWAP_CHAT_EMPTY_TEXT;
  protected readonly noUsableText = SWAP_CHAT_NO_USABLE_TEXT;
  protected readonly limitText = SWAP_CHAT_LIMIT_TEXT;
  protected readonly askingLabel = SWAP_CHAT_ASKING_LABEL;
  protected readonly messageLabel = SWAP_CHAT_MESSAGE_LABEL;
  protected readonly messageHint = SWAP_CHAT_MESSAGE_HINT;
  protected readonly headingId = nextUniqueId('rm-swap-chat-heading');
  protected readonly messageFieldId = nextUniqueId('rm-swap-chat-message');

  protected readonly rows = computed<readonly ChatRow[]>(() => {
    const entries = this.chat().entries;
    const lastErrorId = lastIdOfKind(entries, 'error');
    return entries.map((entry) => this.rowOf(entry, entry.id === lastErrorId));
  });
  protected readonly turnsNote = computed(() => {
    const { remainingTurns, limitReached } = this.chat();
    return remainingTurns === null || limitReached ? null : swapChatTurnsNote(remainingTurns);
  });
  protected readonly messageErrors = computed(() => {
    const error = this.chat().messageError;
    return error === null ? [] : [error];
  });

  /** Computed so the two linked signals below reset only when this value changes, not on every new chat view. */
  private readonly newestReplyId = computed(() => lastIdOfKind(this.chat().entries, 'reply'));
  private readonly newestEntry = computed(() => this.chat().entries.at(-1));

  private readonly messageField = viewChild(TextField);
  private readonly limitNote = viewChild<ElementRef<HTMLElement>>('limitNote');
  private readonly limitReached = computed(() => this.chat().limitReached);
  private lastAnnouncementKey = 0;

  /** The polite live region: the newest answer, or the pick that was just made. */
  private readonly status = linkedSignal<SwapChatEntry | undefined, Announcement>({
    source: this.newestEntry,
    computation: (entry) => this.announce(announcementOf(entry)),
  });
  /** A list of one, so each announcement is a new element in the live region, even a repeated text. */
  protected readonly announcements = computed(() => [this.status()]);
  /** Cleared when an answer arrives; kept when the message was refused or failed. It is read-only while asking, so nothing typed is lost. */
  protected readonly message = linkedSignal<number | null, string>({
    source: this.newestReplyId,
    computation: () => '',
  });

  constructor() {
    afterRenderEffect(() => {
      if (this.limitReached()) {
        this.limitNote()?.nativeElement.focus();
      }
    });
  }

  protected send(event: Event): void {
    event.preventDefault();
    const chat = this.chat();
    if (chat.asking || chat.limitReached) {
      return;
    }
    this.asked.emit(this.message());
  }

  /** The error row disappears when the message is sent again, so focus moves to the field first. */
  protected retry(): void {
    this.messageField()?.focus();
    this.retried.emit();
  }

  protected pick(suggestion: SwapSuggestion): void {
    this.picked.emit(suggestion);
    this.status.set(
      this.announce(swapChatPickedAnnouncement(suggestion.technology, suggestion.skillName)),
    );
  }

  private announce(text: string): Announcement {
    return { key: ++this.lastAnnouncementKey, text };
  }

  private rowOf(entry: SwapChatEntry, isLastError: boolean): ChatRow {
    switch (entry.kind) {
      case 'user':
        return {
          id: entry.id,
          kind: 'user',
          text: entry.text === '' ? SWAP_CHAT_ASKED_FOR_ALTERNATIVES : entry.text,
        };
      case 'reply':
        return {
          id: entry.id,
          kind: 'reply',
          heading: swapChatReplyHeading(entry.suggestions.length),
          cards: entry.suggestions.map((suggestion) => this.cardOf(suggestion)),
        };
      case 'error':
        return {
          id: entry.id,
          kind: 'error',
          message: entry.message,
          canRetry: entry.retryable && isLastError,
        };
    }
  }

  private cardOf(suggestion: SwapSuggestion): SuggestionCard {
    return {
      suggestion,
      holders: swapChatHoldersText(suggestion.poolHolderCount),
      noHolders: suggestion.poolHolderCount === 0,
      inUse: this.pickedSuggestion() === suggestion,
      pickLabel: `Use this: ${suggestion.technology}`,
    };
  }
}

function announcementOf(newest: SwapChatEntry | undefined): string {
  switch (newest?.kind) {
    case 'reply':
      return swapChatReadyAnnouncement(newest.suggestions.length);
    case 'error':
      return newest.message;
    default:
      return '';
  }
}

/** The id of the newest entry of this kind, or null. */
function lastIdOfKind(
  entries: readonly SwapChatEntry[],
  kind: SwapChatEntry['kind'],
): number | null {
  for (let index = entries.length - 1; index >= 0; index--) {
    const entry = entries.at(index);
    if (entry?.kind === kind) {
      return entry.id;
    }
  }
  return null;
}

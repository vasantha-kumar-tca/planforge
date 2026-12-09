import {
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  type ElementRef,
  input,
  linkedSignal,
  output,
  untracked,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { Icon } from '../../../../shared/ui/icon/icon';
import { TextAreaField } from '../../../../shared/ui/text-area-field/text-area-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import {
  type BlueprintChatEntry,
  type BlueprintChatView,
} from '../../data-access/blueprint-discussion.store';
import {
  BLUEPRINT_CHAT_EMPTY_TEXT,
  BLUEPRINT_CHAT_INTRO,
  BLUEPRINT_CHAT_LIMIT_TEXT,
  BLUEPRINT_CHAT_THINKING_LABEL,
  BLUEPRINT_CHAT_TITLE,
  blueprintChatAcceptedAnnouncement,
  blueprintChatLeftOutText,
  blueprintChatMessageHint,
  blueprintChatProposedHeading,
  blueprintChatReadyAnnouncement,
  blueprintChatTurnsAllowedNote,
  blueprintChatTurnsNote,
  blueprintChatUndoneAnnouncement,
} from '../../data-access/blueprint-discussion-messages';
import { type ProposedBlueprintChange } from '../../models/planning.model';
import { BlueprintChangeCardComponent } from '../blueprint-change-card/blueprint-change-card.component';

/** What the live region says; the text is built when it is drawn, so the swap count is current. */
type Announcement =
  | { readonly key: number; readonly kind: 'none' }
  | { readonly key: number; readonly kind: 'text'; readonly text: string }
  | { readonly key: number; readonly kind: 'accepted'; readonly change: ProposedBlueprintChange }
  | { readonly key: number; readonly kind: 'undone'; readonly layer: string };

type ChatRow =
  | { readonly id: number; readonly kind: 'user'; readonly text: string }
  | {
      readonly id: number;
      readonly kind: 'reply';
      readonly answer: string;
      readonly heading: string | null;
      readonly cards: readonly {
        readonly change: ProposedBlueprintChange;
        readonly accepted: boolean;
      }[];
      readonly leftOut: readonly string[];
    }
  | {
      readonly id: number;
      readonly kind: 'error';
      readonly message: string;
      readonly canRetry: boolean;
      readonly canStartOver: boolean;
    };

/**
 * The discussion about the blueprint: what was asked, each answer with its change cards, and the
 * box for the next message. It shows what the API answered and counts nothing. The page owns the
 * conversation and the swaps; this component reports what the user did.
 */
@Component({
  selector: 'rm-blueprint-discussion-dialog',
  imports: [BlueprintChangeCardComponent, Button, Dialog, Icon, TextAreaField],
  templateUrl: './blueprint-discussion-dialog.component.html',
  styleUrl: './blueprint-discussion-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintDiscussionDialogComponent {
  readonly open = input(false);
  readonly chat = input.required<BlueprintChatView>();
  /** How many swaps the draft holds, for the announcement after Accept. */
  readonly swapCount = input(0);
  readonly sent = output<string>();
  readonly retried = output();
  readonly startedOver = output();
  readonly accepted = output<ProposedBlueprintChange>();
  readonly undone = output<string>();
  readonly closed = output();

  protected readonly heading = BLUEPRINT_CHAT_TITLE;
  protected readonly intro = BLUEPRINT_CHAT_INTRO;
  protected readonly emptyText = BLUEPRINT_CHAT_EMPTY_TEXT;
  protected readonly limitText = BLUEPRINT_CHAT_LIMIT_TEXT;
  protected readonly thinkingLabel = BLUEPRINT_CHAT_THINKING_LABEL;
  protected readonly introId = nextUniqueId('rm-blueprint-chat-intro');
  protected readonly messageFieldId = nextUniqueId('rm-blueprint-chat-message');

  protected readonly rows = computed<readonly ChatRow[]>(() => {
    const entries = this.chat().entries;
    const lastErrorId = lastIdOfKind(entries, 'error');
    return entries.map((entry) => rowOf(entry, entry.id === lastErrorId));
  });
  protected readonly isEmpty = computed(() => this.rows().length === 0 && !this.chat().asking);
  protected readonly turnsNote = computed(() => {
    const { remainingTurns, limitReached, turnsFromServer } = this.chat();
    if (limitReached) {
      return null;
    }
    return turnsFromServer
      ? blueprintChatTurnsNote(remainingTurns)
      : blueprintChatTurnsAllowedNote(remainingTurns);
  });
  protected readonly messageHint = computed(() =>
    blueprintChatMessageHint(this.chat().maxMessageCharacters),
  );
  protected readonly messageErrors = computed(() => {
    const error = this.chat().messageError;
    return error === null ? [] : [error];
  });

  private readonly newestReplyId = computed(() => lastIdOfKind(this.chat().entries, 'reply'));
  private readonly newestEntry = computed(() => this.chat().entries.at(-1));
  private lastAnnouncementKey = 0;

  /** The polite live region: the newest answer or error, or the accept or undo just made. */
  private readonly status = linkedSignal<BlueprintChatEntry | undefined, Announcement>({
    source: this.newestEntry,
    computation: (entry) => this.announceEntry(entry),
  });
  /** A list of one, so each announcement is a new element, even a repeated text. */
  protected readonly announcements = computed(() => [
    { key: this.status().key, text: this.textOf(this.status()) },
  ]);
  /** Cleared when an answer arrives; kept when the message was refused or failed. */
  protected readonly message = linkedSignal<number | null, string>({
    source: this.newestReplyId,
    computation: () => '',
  });

  private readonly messageField = viewChild(TextAreaField);
  private readonly limitNote = viewChild<ElementRef<HTMLElement>>('limitNote');
  private readonly entryItems = viewChildren<ElementRef<HTMLElement>>('entryItem');

  constructor() {
    // On open, focus goes to the message field, or to the limit note when no message can be sent.
    afterRenderEffect(() => {
      if (!this.open()) {
        return;
      }
      // Read without tracking: Accept and Undo rebuild the chat, and focus must stay on their button.
      if (untracked(() => this.chat().limitReached)) {
        this.limitNote()?.nativeElement.focus();
      } else {
        this.messageField()?.focus();
      }
    });
    // The newest entry scrolls into view.
    afterRenderEffect(() => {
      const rows = this.rows();
      const asking = this.chat().asking;
      if (rows.length === 0 && !asking) {
        return;
      }
      this.entryItems().at(-1)?.nativeElement.scrollIntoView({ block: 'nearest' });
    });
  }

  protected send(event: Event): void {
    event.preventDefault();
    this.sendMessage();
  }

  /** Enter sends; Shift+Enter adds a line. */
  protected sendOnEnter(event: Event): void {
    if (event instanceof KeyboardEvent && !event.shiftKey && !event.isComposing) {
      event.preventDefault();
      this.sendMessage();
    }
  }

  /** The error row disappears when the message is sent again, so focus moves to the field first. */
  protected retry(): void {
    this.messageField()?.focus();
    this.retried.emit();
  }

  protected accept(change: ProposedBlueprintChange): void {
    this.status.set({ key: ++this.lastAnnouncementKey, kind: 'accepted', change });
    this.accepted.emit(change);
  }

  protected undo(layer: string): void {
    this.status.set({ key: ++this.lastAnnouncementKey, kind: 'undone', layer });
    this.undone.emit(layer);
  }

  private sendMessage(): void {
    const chat = this.chat();
    if (chat.asking || chat.limitReached) {
      return;
    }
    this.sent.emit(this.message());
  }

  private announceEntry(entry: BlueprintChatEntry | undefined): Announcement {
    const key = ++this.lastAnnouncementKey;
    switch (entry?.kind) {
      case 'reply':
        return {
          key,
          kind: 'text',
          text: blueprintChatReadyAnnouncement(entry.changes.length),
        };
      case 'error':
        return { key, kind: 'text', text: entry.message };
      default:
        return { key, kind: 'none' };
    }
  }

  private textOf(announcement: Announcement): string {
    switch (announcement.kind) {
      case 'text':
        return announcement.text;
      case 'accepted':
        return blueprintChatAcceptedAnnouncement(
          announcement.change.technology,
          announcement.change.layer,
          this.swapCount(),
        );
      case 'undone':
        return blueprintChatUndoneAnnouncement(announcement.layer);
      case 'none':
        return '';
    }
  }
}

function rowOf(entry: BlueprintChatEntry, isLastError: boolean): ChatRow {
  switch (entry.kind) {
    case 'user':
      return { id: entry.id, kind: 'user', text: entry.text };
    case 'reply':
      return {
        id: entry.id,
        kind: 'reply',
        answer: entry.answer,
        heading:
          entry.changes.length === 0 ? null : blueprintChatProposedHeading(entry.changes.length),
        cards: entry.changes,
        leftOut: entry.mandatedLayersLeftOut.map((layer) => blueprintChatLeftOutText(layer)),
      };
    case 'error':
      return {
        id: entry.id,
        kind: 'error',
        message: entry.message,
        canRetry: entry.action === 'retry' && isLastError,
        canStartOver: entry.action === 'startOver' && isLastError,
      };
  }
}

/** The id of the newest entry of this kind, or null. */
function lastIdOfKind(
  entries: readonly BlueprintChatEntry[],
  kind: BlueprintChatEntry['kind'],
): number | null {
  for (let index = entries.length - 1; index >= 0; index--) {
    const entry = entries.at(index);
    if (entry?.kind === kind) {
      return entry.id;
    }
  }
  return null;
}

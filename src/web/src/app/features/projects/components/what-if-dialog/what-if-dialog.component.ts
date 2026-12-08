import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { Icon } from '../../../../shared/ui/icon/icon';
import { TextAreaField } from '../../../../shared/ui/text-area-field/text-area-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type WhatIfBusy, type WhatIfEntry } from '../../data-access/what-if.store';
import {
  WHAT_IF_EMPTY_TEXT,
  WHAT_IF_HEADING,
  WHAT_IF_INTRO,
  WHAT_IF_MAX_LENGTH,
  WHAT_IF_READING_LABEL,
  WHAT_IF_REJECTED_HEADING,
  whatIfAppliedText,
  whatIfCompareLabel,
} from '../../data-access/what-if-messages';
import {
  type WhatIfClosedState,
  WhatIfPreviewComponent,
} from '../what-if-preview/what-if-preview.component';
import { WhatIfQuestionComponent } from '../what-if-question/what-if-question.component';
import { type CompareChoice } from '../plan-versions-dialog/plan-versions-dialog.component';

/** The user's answer to "which one do you mean?". */
export interface WhatIfPersonChoice {
  readonly changeIndex: number;
  readonly memberId: string;
}

interface LogRow {
  readonly entry: WhatIfEntry;
  /** "Saved as version N…" and the Compare label, for an applied entry. */
  readonly appliedText: string;
  readonly compareLabel: string;
  /** The entry is the last one: only it offers Try again or Reload plan. */
  readonly isLast: boolean;
  /** Only the newest open preview takes a decision. */
  readonly actionable: boolean;
  readonly closedState: WhatIfClosedState | null;
}

function lastOpenPreviewIndex(entries: readonly WhatIfEntry[]): number {
  for (let index = entries.length - 1; index >= 0; index--) {
    const entry = entries[index];
    if (entry.kind === 'preview' && entry.state === 'open') {
      return index;
    }
  }
  return -1;
}

/**
 * The Rebalance chat: a log of what the user wrote and what the API understood, and a box to write
 * the next message. It owns no data: the page decides what each request does.
 */
@Component({
  selector: 'rm-what-if-dialog',
  imports: [Button, Dialog, Icon, TextAreaField, WhatIfPreviewComponent, WhatIfQuestionComponent],
  templateUrl: './what-if-dialog.component.html',
  styleUrl: './what-if-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WhatIfDialogComponent {
  readonly open = input(false);
  readonly entries = input.required<readonly WhatIfEntry[]>();
  readonly state = input<WhatIfBusy>('idle');
  /** A problem with the message itself, shown under the box. */
  readonly fieldError = input<string | null>(null);

  readonly sent = output<string>();
  readonly personChosen = output<WhatIfPersonChoice>();
  readonly applyRequested = output();
  readonly discardRequested = output();
  readonly retryRequested = output();
  readonly compareRequested = output<CompareChoice>();
  readonly reloadRequested = output();
  readonly closed = output();

  protected readonly heading = WHAT_IF_HEADING;
  protected readonly intro = WHAT_IF_INTRO;
  protected readonly emptyText = WHAT_IF_EMPTY_TEXT;
  protected readonly readingLabel = WHAT_IF_READING_LABEL;
  protected readonly rejectedHeading = WHAT_IF_REJECTED_HEADING;
  protected readonly introId = nextUniqueId('rm-what-if-intro');
  protected readonly inputId = nextUniqueId('rm-what-if-message');
  protected readonly message = signal('');

  protected readonly applying = computed(() => this.state() === 'applying');
  protected readonly busy = computed(() => this.state() !== 'idle');
  protected readonly fieldErrors = computed(() => {
    const error = this.fieldError();
    return error === null ? [] : [error];
  });
  protected readonly isEmpty = computed(() => this.entries().length === 0 && !this.busy());

  protected readonly rows = computed<LogRow[]>(() => {
    const entries = this.entries();
    const lastOpen = lastOpenPreviewIndex(entries);
    return entries.map((entry, index) => ({
      entry,
      appliedText: entry.kind === 'applied' ? whatIfAppliedText(entry.number) : '',
      compareLabel: entry.kind === 'applied' ? whatIfCompareLabel(entry.previousNumber) : '',
      isLast: index === entries.length - 1,
      actionable: index === lastOpen,
      closedState: entry.kind === 'preview' && entry.state !== 'open' ? entry.state : null,
    }));
  });

  /** The text is cleared once it is on its way; one the store will refuse stays so it can be corrected. */
  protected send(): void {
    const text = this.message();
    this.sent.emit(text);
    const length = text.trim().length;
    if (length > 0 && length <= WHAT_IF_MAX_LENGTH) {
      this.message.set('');
    }
  }

  protected escape(): void {
    if (!this.applying()) {
      this.closed.emit();
    }
  }
}

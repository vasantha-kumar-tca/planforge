import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';
import { Button } from '../../../../shared/ui/button/button';
import { Icon, type IconName } from '../../../../shared/ui/icon/icon';
import {
  WHAT_IF_NO_CHANGES_TEXT,
  WHAT_IF_UNRECOGNISED_NOTE,
  whatIfApplyLabel,
} from '../../data-access/what-if-messages';
import {
  changePhrase,
  placeholderSkillsText,
  previewSubjectOf,
  rejectionText,
} from '../../data-access/what-if-view';
import { type WhatIfChange, type WhatIfPreview } from '../../models/what-if.model';

/** Why a card no longer takes a decision. */
export type WhatIfClosedState = 'discarded' | 'replaced' | 'applied' | 'stale';

interface ChangeRow {
  readonly key: number;
  readonly status: WhatIfChange['status'];
  readonly icon: IconName | null;
  readonly statusWord: string;
  readonly phrase: string;
  readonly skills: string;
  readonly isPlaceholder: boolean;
  /** Why it was not applied, or what the user still has to choose. */
  readonly note: string | null;
}

interface MemberRow {
  readonly key: string;
  readonly name: string;
  readonly isPlaceholder: boolean;
  readonly hours: string;
}

const STATUS_WORDS: Readonly<Record<WhatIfChange['status'], string>> = {
  ready: 'Ready',
  rejected: 'Not applied',
  needsChoice: 'Needs a choice',
};

const CHOICE_NOTE = 'Choose a person below.';

function closedText(state: WhatIfClosedState, appliedNumber: number | null): string {
  switch (state) {
    case 'discarded':
      return 'Discarded';
    case 'replaced':
      return 'Replaced by a newer preview';
    case 'applied':
      return `Applied as version ${String(appliedNumber ?? '')}`;
    case 'stale':
      return 'Out of date: the plan changed';
  }
}

/**
 * What the chat understood: each change with a status word and icon, what it would do to the
 * hours, and the Discard and Apply buttons while this is the open preview. Every word and number
 * comes from the API; nothing is calculated here.
 */
@Component({
  selector: 'rm-what-if-preview',
  imports: [Button, Icon],
  templateUrl: './what-if-preview.component.html',
  styleUrl: './what-if-preview.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WhatIfPreviewComponent {
  readonly preview = input.required<WhatIfPreview>();
  /** This is the newest open preview: it shows Discard and Apply. */
  readonly actionable = input(false);
  readonly closedState = input<WhatIfClosedState | null>(null);
  /** The version this preview made, for the "Applied as version" line. */
  readonly appliedNumber = input<number | null>(null);
  /** The version is being saved. */
  readonly applying = input(false);

  readonly applyRequested = output();
  readonly discardRequested = output();

  protected readonly noChangesText = WHAT_IF_NO_CHANGES_TEXT;
  protected readonly unrecognisedNote = WHAT_IF_UNRECOGNISED_NOTE;
  protected readonly placeholderTag = 'Placeholder';

  protected readonly rows = computed<ChangeRow[]>(() =>
    this.preview().changes.map((change) => ({
      key: change.index,
      status: change.status,
      icon: change.status === 'ready' ? 'check' : change.status === 'rejected' ? 'close' : null,
      statusWord: STATUS_WORDS[change.status],
      phrase: changePhrase(previewSubjectOf(change)),
      skills: placeholderSkillsText(change.placeholderSkills),
      isPlaceholder: change.kind === 'addPlaceholder',
      note:
        change.status === 'rejected'
          ? rejectionText(change)
          : change.status === 'needsChoice'
            ? CHOICE_NOTE
            : null,
    })),
  );

  protected readonly memberRows = computed<MemberRow[]>(() =>
    (this.preview().impact?.memberHours ?? []).map((member) => ({
      key: member.memberId,
      name: member.memberName ?? FORMER_MEMBER_NAME,
      isPlaceholder: member.isPlaceholder,
      hours: `${String(member.fromHours)} h → ${String(member.toHours)} h`,
    })),
  );
  protected readonly unassignedTasks = computed(
    () => this.preview().impact?.newlyUnassignedTasks ?? [],
  );
  protected readonly hasEffect = computed(
    () => this.memberRows().length > 0 || this.unassignedTasks().length > 0,
  );
  protected readonly applyLabel = computed(() =>
    whatIfApplyLabel(this.preview().basedOnVersionNumber + 1),
  );
  protected readonly closedLine = computed(() => {
    const state = this.closedState();
    return state === null ? null : closedText(state, this.appliedNumber());
  });
}

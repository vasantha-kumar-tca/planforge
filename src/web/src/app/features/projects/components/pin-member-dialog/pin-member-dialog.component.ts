import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  effect,
  computed,
  input,
  linkedSignal,
  output,
  signal,
  viewChildren,
} from '@angular/core';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type MemberUtilisation, type PlanTask } from '../../models/plan.model';

/** What the dialog needs to know about the task. */
export type PinnableTask = Pick<
  PlanTask,
  'taskId' | 'title' | 'skillName' | 'minimumProficiency' | 'estimatedHours' | 'pinnedMemberId'
>;

const CHOOSE_A_PERSON = 'Choose a person.';

interface PersonOption {
  readonly memberId: string;
  readonly name: string;
  readonly load: string;
}

/**
 * Asks who a task goes to, whole. Every person in the pool can be chosen: the plan says why the
 * task stays unassigned when the person lacks the skill or the hours. Rendered only while open.
 */
@Component({
  selector: 'rm-pin-member-dialog',
  imports: [Button, Dialog],
  templateUrl: './pin-member-dialog.component.html',
  styleUrl: './pin-member-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PinMemberDialogComponent {
  readonly task = input.required<PinnableTask>();
  readonly members = input.required<readonly MemberUtilisation[]>();
  /** The pin is being saved. */
  readonly busy = input(false);
  /** The API's message or "Could not save the pin", shown under the people. */
  readonly error = input<string | null>(null);
  readonly pinChosen = output<string>();
  /** Escape or Cancel: closes without a change; focus returns to the control that opened it. */
  readonly cancelled = output();

  protected readonly introId = nextUniqueId('rm-pin-intro');
  protected readonly hintId = nextUniqueId('rm-pin-hint');
  protected readonly errorId = nextUniqueId('rm-pin-error');
  protected readonly groupName = nextUniqueId('rm-pin-person');

  /** The person chosen; starts at the current pin, or nothing. */
  protected readonly chosen = linkedSignal<string | null>(() => this.task().pinnedMemberId);
  private readonly chooseError = signal<string | null>(null);
  protected readonly message = computed(() => this.chooseError() ?? this.error());

  protected readonly isRepin = computed(() => this.task().pinnedMemberId !== null);
  protected readonly heading = computed(() => {
    const { taskId, title } = this.task();
    return this.isRepin() ? `Change pin for ${taskId} ${title}` : `Pin ${taskId} ${title}`;
  });
  protected readonly needs = computed(() => {
    const task = this.task();
    return `Needs ${task.skillName}, level ${String(task.minimumProficiency)}+ · ${String(task.estimatedHours)} h`;
  });
  protected readonly options = computed<PersonOption[]>(() =>
    this.members().map((member) => ({
      memberId: member.memberId,
      name: member.memberName ?? FORMER_MEMBER_NAME,
      load: `${String(member.assignedHours)} of ${String(member.availableHours)} h assigned`,
    })),
  );
  /** The radio that takes focus when the dialog opens: the current pin, else the first. */
  protected readonly initialMemberId = computed(() => {
    const options = this.options();
    const pinned = this.task().pinnedMemberId;
    return options.some((option) => option.memberId === pinned)
      ? pinned
      : (options[0]?.memberId ?? null);
  });

  private readonly radios = viewChildren<ElementRef<HTMLInputElement>>('radio');

  constructor() {
    // The API's message is read where the choice is: focus goes back to the people.
    effect(() => {
      if (this.error() !== null) {
        const radios = this.radios();
        const target = radios.find((radio) => radio.nativeElement.checked) ?? radios.at(0);
        target?.nativeElement.focus();
      }
    });
  }

  protected choose(memberId: string): void {
    this.chosen.set(memberId);
    this.chooseError.set(null);
  }

  protected submit(): void {
    const memberId = this.chosen();
    if (this.busy()) {
      return;
    }
    if (memberId === null) {
      this.chooseError.set(CHOOSE_A_PERSON);
      this.radios().at(0)?.nativeElement.focus();
      return;
    }
    this.pinChosen.emit(memberId);
  }
}

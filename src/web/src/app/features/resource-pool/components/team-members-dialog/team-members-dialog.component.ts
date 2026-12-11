import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { type ChoiceOption } from '../../../../shared/ui/choice-group/choice-option';
import { CheckboxList } from '../../../../shared/ui/choice-group/checkbox-list';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type Team } from '../../data-access/models/team.model';
import { type TeamMember } from '../../data-access/models/team-member.model';
import { TEAM_GONE_MESSAGE } from '../../data-access/resource-pool-messages';

const NO_TEAM_TEXT = 'No team';

/**
 * Chooses who is in one team. Members already in this team start checked; every other member
 * shows where they are now ("No team" or "In Mobile"), because checking one moves them here.
 * It reports the checked member ids; the API makes the team exactly that list.
 */
@Component({
  selector: 'rm-team-members-dialog',
  imports: [Button, CheckboxList, Dialog],
  templateUrl: './team-members-dialog.component.html',
  styleUrl: './team-members-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamMembersDialogComponent {
  readonly team = input.required<Team>();
  readonly members = input.required<readonly TeamMember[]>();
  readonly saving = input(false);
  readonly formError = input<string | null>(null);
  /** The team was deleted meanwhile: the list is replaced by a message and Close. */
  readonly teamGone = input(false);
  readonly save = output<readonly string[]>();
  readonly cancelled = output();

  protected readonly formId = nextUniqueId('rm-team-members');
  protected readonly goneMessage = TEAM_GONE_MESSAGE;
  protected readonly heading = computed(() => `Members of ${this.team().name}`);
  protected readonly checked = linkedSignal<readonly string[]>(() =>
    this.members()
      .filter((member) => member.teamId === this.team().id)
      .map((member) => member.id),
  );
  protected readonly options = computed<readonly ChoiceOption[]>(() =>
    this.members().map((member) => ({
      value: member.id,
      label: member.name,
      trailing: this.trailingOf(member),
    })),
  );
  protected readonly errors = computed(() => {
    const formError = this.formError();
    return formError === null ? [] : [formError];
  });

  private readonly injector = inject(Injector);
  private readonly closeButton = viewChild<string, ElementRef<HTMLButtonElement>>('closeButton', {
    read: ElementRef,
  });

  constructor() {
    effect(() => {
      if (this.teamGone()) {
        afterNextRender(() => this.closeButton()?.nativeElement.focus(), {
          injector: this.injector,
        });
      }
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (!this.saving()) {
      this.save.emit(this.checked());
    }
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }

  /** Members of this team show nothing extra; the others show the team they would leave. */
  private trailingOf(member: TeamMember): string | undefined {
    if (member.teamId === this.team().id) {
      return undefined;
    }
    return member.teamName === null ? NO_TEAM_TEXT : `In ${member.teamName}`;
  }
}

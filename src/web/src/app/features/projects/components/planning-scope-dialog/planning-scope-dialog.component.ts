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
import { RouterLink } from '@angular/router';
import { formatCount } from '../../../../shared/format/format-count';
import { Button } from '../../../../shared/ui/button/button';
import { CheckboxList } from '../../../../shared/ui/choice-group/checkbox-list';
import { type ChoiceOption } from '../../../../shared/ui/choice-group/choice-option';
import { RadioGroup } from '../../../../shared/ui/choice-group/radio-group';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type TeamsState } from '../../data-access/planning-scope.store';
import {
  type PlanningScope,
  type PlanningScopeMode,
  type StartPlanningRunRequest,
  type TeamOption,
} from '../../models/planning.model';

const TEAMS_MODE: PlanningScopeMode = 'Teams';

/**
 * Asks who the plan is for before planning starts: the entire pool (the default), only the
 * members of some teams, or the best technology whatever the team can do. It reports the choice
 * and shows the error of a refused start; the page starts the run.
 */
@Component({
  selector: 'rm-planning-scope-dialog',
  imports: [Button, CheckboxList, Dialog, RadioGroup, RouterLink],
  templateUrl: './planning-scope-dialog.component.html',
  styleUrl: './planning-scope-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanningScopeDialogComponent {
  readonly teams = input.required<readonly TeamOption[]>();
  readonly teamsState = input.required<TeamsState>();
  /** The scope to start from, such as the one the last run used; teams that are gone are not picked. */
  readonly initialScope = input<PlanningScope | null>(null);
  readonly busy = input(false);
  /** Why the last start was refused, or null. */
  readonly error = input<string | null>(null);
  readonly start = output<StartPlanningRunRequest>();
  readonly cancelled = output();
  readonly retryTeams = output();

  protected readonly formId = nextUniqueId('rm-planning-scope');
  protected readonly reasonId = nextUniqueId('rm-planning-scope-reason');
  protected readonly mode = linkedSignal<string>(() => {
    const initial = this.initialScope()?.mode ?? 'EntirePool';
    return initial === TEAMS_MODE && this.hasNoTeams() ? 'EntirePool' : initial;
  });
  protected readonly pickedTeamIds = linkedSignal<readonly string[]>(() => {
    const usedIds = this.initialScope()?.teamIds ?? [];
    return this.teams()
      .filter((team) => team.memberCount > 0 && usedIds.includes(team.id))
      .map((team) => team.id);
  });

  protected readonly hasNoTeams = computed(
    () => this.teamsState() === 'ready' && this.teams().length === 0,
  );
  protected readonly modeOptions = computed<readonly ChoiceOption[]>(() => [
    {
      value: 'EntirePool',
      label: 'Entire pool',
      hint: "Every member. Technology follows the team's skills.",
    },
    {
      value: TEAMS_MODE,
      label: 'Teams',
      hint: 'Only members of the teams you pick.',
      disabled: this.hasNoTeams(),
    },
    {
      value: 'BestTechnology',
      label: 'Best technology',
      hint: "Pick the best technology, ignoring the team's skills. Tasks still go to the entire pool; gaps show who to hire or upskill.",
    },
  ]);
  protected readonly teamOptions = computed<readonly ChoiceOption[]>(() =>
    this.teams().map((team) => ({
      value: team.id,
      label: team.name,
      trailing: team.memberCount === 0 ? null : formatCount(team.memberCount, 'member', 'members'),
      hint: team.memberCount === 0 ? 'No members' : null,
      disabled: team.memberCount === 0,
    })),
  );
  protected readonly isTeamsMode = computed(() => this.mode() === TEAMS_MODE);
  protected readonly needsTeam = computed(
    () => this.isTeamsMode() && this.pickedTeamIds().length === 0,
  );

  private readonly injector = inject(Injector);
  private readonly radioGroup = viewChild(RadioGroup);
  private readonly errorSummary = viewChild<string, ElementRef<HTMLElement>>('errorSummary', {
    read: ElementRef,
  });

  constructor() {
    afterNextRender(() => this.radioGroup()?.focusChecked(), { injector: this.injector });
    effect(() => {
      if (this.error() !== null) {
        afterNextRender(() => this.errorSummary()?.nativeElement.focus(), {
          injector: this.injector,
        });
      }
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.needsTeam()) {
      return;
    }
    const mode = this.modeValue();
    this.start.emit({ mode, teamIds: mode === TEAMS_MODE ? this.pickedTeamIds() : [] });
  }

  protected requestCancel(): void {
    if (!this.busy()) {
      this.cancelled.emit();
    }
  }

  private modeValue(): PlanningScopeMode {
    const mode = this.mode();
    return mode === TEAMS_MODE || mode === 'BestTechnology' ? mode : 'EntirePool';
  }
}

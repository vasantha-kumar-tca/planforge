import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  ElementRef,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import {
  ErrorSummary,
  type ErrorSummaryItem,
} from '../../../../shared/ui/error-summary/error-summary';
import { NumberField } from '../../../../shared/ui/number-field/number-field';
import { numberFieldChars } from '../../../../shared/ui/number-field/number-step';
import { SelectField, type SelectOption } from '../../../../shared/ui/select-field/select-field';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type FieldErrors } from '../../data-access/models/field-errors.model';
import { type Team } from '../../data-access/models/team.model';
import {
  type TeamMember,
  type UpdateTeamMemberRequest,
} from '../../data-access/models/team-member.model';
import { type TeamMemberRules } from '../../data-access/models/team-member-rules.model';
import { formatHours } from '../../hours-format';
import {
  SkillRowsEditorComponent,
  type SkillRowDraft,
  type SkillRowEdit,
} from '../skill-rows-editor/skill-rows-editor.component';
import {
  HOURS_KEY,
  NAME_KEY,
  SKILLS_KEY,
  TEAM_KEY,
  YEARS_KEY,
  buildSummaryItems,
  hoursFieldIdOf,
  nameFieldIdOf,
  checkFormShape,
  isSkillRowKey,
  rowErrorsOf,
  skillErrorKey,
  teamFieldIdOf,
  yearsFieldIdOf,
} from './team-member-form-errors';

/** One click or arrow key changes the total years by this many. */
const YEARS_STEP = 1;

/** One click or arrow key changes the weekly capacity by this many hours. */
const CAPACITY_STEP_HOURS = 1;

export type TeamMemberFormMode = 'add' | 'edit';

/** The select's value for "No team"; the request sends null for it. */
const NO_TEAM = '';

/** Blank when the years are not recorded. */
function yearsText(years: number | null): string {
  return years === null ? '' : String(years);
}

/** The hint under the hours field, from the API's limits: nothing in it is a literal limit. */
function capacityHint(rules: TeamMemberRules, mode: TeamMemberFormMode): string {
  const places = rules.maximumWeeklyCapacityDecimalPlaces;
  const maximum = `Up to ${formatHours(rules.maximumWeeklyCapacityHours)} hours`;
  const precision =
    places === 0
      ? ', whole hours only.'
      : `, with at most ${String(places)} decimal ${places === 1 ? 'place' : 'places'}, for example 37.5.`;
  const start =
    mode === 'add'
      ? `New members start at ${formatHours(rules.defaultWeeklyCapacityHours)} hours. `
      : '';
  return `${start}${maximum}${precision}`;
}

function yearsHint(rules: TeamMemberRules): string {
  return `Whole years from ${String(rules.minimumYearsOfExperience)} to ${String(rules.maximumYearsOfExperience)}. Leave blank if not known.`;
}

/**
 * The add and edit dialog. It owns only the draft while it is open, and makes the checks the
 * API cannot (the hours are a number, every skill has a proficiency, years are whole numbers); everything else is the
 * API's rule, shown back as the API's message under the matching field and in the error summary.
 * The page creates it when the dialog opens and destroys it when the dialog closes.
 */
@Component({
  selector: 'rm-team-member-form',
  imports: [
    Button,
    Dialog,
    ErrorSummary,
    NumberField,
    SelectField,
    SkillRowsEditorComponent,
    TextField,
  ],
  templateUrl: './team-member-form.component.html',
  styleUrl: './team-member-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamMemberFormComponent {
  readonly mode = input.required<TeamMemberFormMode>();
  /** The member to start from in edit mode; null when adding. */
  readonly member = input<TeamMember | null>(null);
  readonly rules = input.required<TeamMemberRules>();
  /** The teams to choose from; the member can be in one team or none. */
  readonly teams = input<readonly Team[]>([]);
  /** The API's `errors` for the last save, keyed as the API sends them. */
  readonly fieldErrors = input<FieldErrors>({});
  /** A message for a failed save that has no field, shown in the summary. */
  readonly formError = input<string | null>(null);
  /** The member was deleted meanwhile: the form is replaced by a message and Close. */
  readonly memberGone = input(false);
  readonly saving = input(false);
  /** The request to send: in add mode too, the hours are always sent. */
  readonly submitted = output<UpdateTeamMemberRequest>();
  readonly cancelled = output();
  /** The `errors` key of a field the user changed, so its message can be dropped. */
  readonly fieldEdited = output<string>();

  protected readonly formId = nextUniqueId('rm-member-form');
  protected readonly nameFieldId = nameFieldIdOf(this.formId);
  protected readonly teamFieldId = teamFieldIdOf(this.formId);
  protected readonly hoursFieldId = hoursFieldIdOf(this.formId);
  protected readonly yearsFieldId = yearsFieldIdOf(this.formId);
  protected readonly introId = `${this.formId}-intro`;
  protected readonly title = computed(() => {
    const member = this.member();
    return this.mode() === 'edit' && member !== null ? `Edit ${member.name}` : 'Add team member';
  });
  protected readonly teamOptions = computed<readonly SelectOption[]>(() => [
    { value: NO_TEAM, label: 'No team' },
    ...this.teams().map((team) => ({ value: team.id, label: team.name })),
  ]);
  protected readonly hoursHint = computed(() => capacityHint(this.rules(), this.mode()));
  /** Also the stepper's minimum: the API wants hours above 0, so stepping never goes below one step. */
  protected readonly capacityStep = CAPACITY_STEP_HOURS;
  protected readonly yearsHint = computed(() => yearsHint(this.rules()));
  protected readonly yearsChars = computed(() =>
    numberFieldChars(this.rules().maximumYearsOfExperience, 0),
  );
  protected readonly yearsStep = YEARS_STEP;
  protected readonly hoursChars = computed(() =>
    numberFieldChars(
      this.rules().maximumWeeklyCapacityHours,
      this.rules().maximumWeeklyCapacityDecimalPlaces,
    ),
  );

  protected readonly name = linkedSignal(() => this.member()?.name ?? '');
  protected readonly team = linkedSignal(() => this.member()?.teamId ?? NO_TEAM);
  protected readonly hours = linkedSignal(() =>
    formatHours(this.member()?.weeklyCapacityHours ?? this.rules().defaultWeeklyCapacityHours),
  );
  protected readonly years = linkedSignal(() =>
    yearsText(this.member()?.yearsOfExperience ?? null),
  );
  protected readonly rows = linkedSignal<readonly SkillRowDraft[]>(() => {
    const member = this.member();
    return member === null
      ? [{ name: '', proficiency: null, years: '' }]
      : member.skills.map((skill) => ({
          name: skill.name,
          proficiency: skill.proficiency,
          years: yearsText(skill.yearsOfExperience),
        }));
  });

  /** What the user sees: the API's errors, with the UI's own shape errors over them. */
  private readonly shapeErrors = signal<FieldErrors>({});
  private readonly errors = computed<FieldErrors>(() => ({
    ...this.fieldErrors(),
    ...this.shapeErrors(),
  }));
  protected readonly nameErrors = computed(() => this.errors()[NAME_KEY] ?? []);
  protected readonly teamErrors = computed(() => this.errors()[TEAM_KEY] ?? []);
  protected readonly hoursErrors = computed(() => this.errors()[HOURS_KEY] ?? []);
  protected readonly yearsErrors = computed(() => this.errors()[YEARS_KEY] ?? []);
  protected readonly skillsErrors = computed(() => this.errors()[SKILLS_KEY] ?? []);
  protected readonly rowErrors = computed(() => rowErrorsOf(this.errors(), this.rows().length));

  /** The summary keeps its items until the next Save, even after a field's message is dropped. */
  protected readonly summaryItems = signal<readonly ErrorSummaryItem[]>([]);

  private readonly injector = inject(Injector);
  private readonly nameField = viewChild(TextField);
  private readonly summary = viewChild(ErrorSummary);
  private readonly closeButton = viewChild<string, ElementRef<HTMLButtonElement>>('closeButton', {
    read: ElementRef,
  });
  private wasSaving = false;

  constructor() {
    afterNextRender(() => this.nameField()?.focus(), { injector: this.injector });
    effect(() => {
      const saving = this.saving();
      untracked(() => {
        if (this.wasSaving && !saving) {
          this.showFailureSummary();
        }
        this.wasSaving = saving;
      });
    });
    effect(() => {
      if (this.memberGone()) {
        afterNextRender(() => this.closeButton()?.nativeElement.focus(), {
          injector: this.injector,
        });
      }
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.saving()) {
      return;
    }
    const check = checkFormShape(this.hours(), this.years(), this.rows());
    if (!check.valid) {
      this.shapeErrors.set(check.errors);
      this.showFailureSummary();
      return;
    }
    this.shapeErrors.set({});
    this.submitted.emit({
      name: this.name(),
      teamId: this.team() === NO_TEAM ? null : this.team(),
      weeklyCapacityHours: check.hours,
      yearsOfExperience: check.yearsOfExperience,
      skills: check.skills,
    });
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }

  protected editName(value: string): void {
    this.name.set(value);
    this.markEdited(NAME_KEY);
  }

  protected editTeam(value: string): void {
    this.team.set(value);
    this.markEdited(TEAM_KEY);
  }

  protected editHours(value: string): void {
    this.hours.set(value);
    this.markEdited(HOURS_KEY);
  }

  protected editYears(value: string): void {
    this.years.set(value);
    this.markEdited(YEARS_KEY);
  }

  protected onRowAdded(): void {
    this.markEdited(SKILLS_KEY);
  }

  protected onRowEdited(edit: SkillRowEdit): void {
    this.markEdited(skillErrorKey(edit.index, edit.property));
  }

  /** Row numbers shift, so every message that names a row is out of date. */
  protected onRowRemoved(): void {
    const stale = [...Object.keys(this.fieldErrors()), ...Object.keys(this.shapeErrors())].filter(
      isSkillRowKey,
    );
    for (const key of stale) {
      this.markEdited(key);
    }
  }

  private markEdited(key: string): void {
    if (key in this.shapeErrors()) {
      this.shapeErrors.update((errors) =>
        Object.fromEntries(Object.entries(errors).filter(([errorKey]) => errorKey !== key)),
      );
    }
    if (key in this.fieldErrors()) {
      this.fieldEdited.emit(key);
    }
  }

  private showFailureSummary(): void {
    const items = buildSummaryItems(
      this.errors(),
      this.rows().length,
      this.formError(),
      this.formId,
    );
    this.summaryItems.set(items);
    if (items.length > 0) {
      afterNextRender(() => this.summary()?.focus(), { injector: this.injector });
    }
  }
}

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
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { DetailsPanel } from '../../../../shared/ui/details-panel/details-panel';
import {
  ErrorSummary,
  type ErrorSummaryItem,
} from '../../../../shared/ui/error-summary/error-summary';
import { NumberField } from '../../../../shared/ui/number-field/number-field';
import { numberFieldChars } from '../../../../shared/ui/number-field/number-step';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type FieldErrors } from '../../data-access/project-errors';
import { type ProjectDraft, type ProjectRules } from '../../models/project.model';
import {
  DURATION_KEY,
  NAME_KEY,
  buildSummaryItems,
  checkFormShape,
  durationFieldIdOf,
  nameFieldIdOf,
} from './project-form-errors';

/** One click or arrow key changes the duration by this many weeks. */
const DURATION_STEP_WEEKS = 1;

/** A new project starts at the shortest common plan length: one week. */
const DEFAULT_DURATION_WEEKS = 1;

/** The lowest duration the buttons step to until the rules arrive and give the real minimum. */
const DURATION_MIN_WEEKS_WITHOUT_RULES = 1;

/** Width of the duration field until the rules arrive (the number field's own default). */
const DURATION_CHARS_WITHOUT_RULES = 6;

export type ProjectFormMode = 'create' | 'edit';

/** The part of a project the form starts from in edit mode. */
export interface ProjectFormSource {
  readonly name: string;
  readonly durationWeeks: number;
}

function nameHint(rules: ProjectRules | null): string | null {
  return rules === null ? null : `At most ${String(rules.maxNameLength)} characters.`;
}

function durationHint(rules: ProjectRules | null): string {
  return rules === null
    ? 'Whole weeks, for example 12.'
    : `Whole weeks from ${String(rules.minDurationWeeks)} to ${String(rules.maxDurationWeeks)}, for example 12.`;
}

/**
 * The create and edit form, in a details panel: a column beside the table from 1200px, a sheet below. It owns only the draft while it is open and makes the one check the
 * API cannot (the duration is a whole number); everything else is the API's rule, shown back as
 * the API's message under the matching field and in the error summary. The page creates it when
 * the form opens and destroys it when the form closes.
 */
@Component({
  selector: 'rm-project-form',
  imports: [Button, DetailsPanel, ErrorSummary, NumberField, TextField],
  templateUrl: './project-form.component.html',
  styleUrl: './project-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectFormComponent {
  readonly mode = input.required<ProjectFormMode>();
  /** The project to start from in edit mode; null when creating. */
  readonly project = input<ProjectFormSource | null>(null);
  /** The API's limits; null when they could not be loaded. */
  readonly rules = input<ProjectRules | null>(null);
  /** The API's `errors` for the last save, keyed as the API sends them. */
  readonly fieldErrors = input<FieldErrors>({});
  /** A message for a failed save that has no field, shown in the summary. */
  readonly formError = input<string | null>(null);
  /** The project was deleted meanwhile: the form is replaced by a message and Close. */
  readonly projectGone = input(false);
  readonly saving = input(false);
  readonly submitted = output<ProjectDraft>();
  readonly cancelled = output();
  /** The `errors` key of a field the user changed, so its message can be dropped. */
  readonly fieldEdited = output<string>();

  protected readonly formId = nextUniqueId('rm-project-form');
  protected readonly nameFieldId = nameFieldIdOf(this.formId);
  protected readonly durationFieldId = durationFieldIdOf(this.formId);
  protected readonly introId = `${this.formId}-intro`;
  protected readonly title = computed(() => {
    const project = this.project();
    return this.mode() === 'edit' && project !== null ? `Edit ${project.name}` : 'Create project';
  });
  protected readonly nameHint = computed(() => nameHint(this.rules()));
  protected readonly durationHint = computed(() => durationHint(this.rules()));
  protected readonly durationStep = DURATION_STEP_WEEKS;
  protected readonly durationMin = computed(
    () => this.rules()?.minDurationWeeks ?? DURATION_MIN_WEEKS_WITHOUT_RULES,
  );
  protected readonly durationMax = computed(() => this.rules()?.maxDurationWeeks ?? null);
  protected readonly durationChars = computed(() => {
    const max = this.durationMax();
    return max === null ? DURATION_CHARS_WITHOUT_RULES : numberFieldChars(max, 0);
  });

  protected readonly name = linkedSignal(() => this.project()?.name ?? '');
  protected readonly duration = linkedSignal(() =>
    this.mode() === 'create'
      ? String(DEFAULT_DURATION_WEEKS)
      : String(this.project()?.durationWeeks ?? ''),
  );

  /** What the user sees: the API's errors, with the UI's own shape error over them. */
  private readonly shapeErrors = signal<FieldErrors>({});
  private readonly errors = computed<FieldErrors>(() => ({
    ...this.fieldErrors(),
    ...this.shapeErrors(),
  }));
  protected readonly nameErrors = computed(() => this.errors()[NAME_KEY] ?? []);
  protected readonly durationErrors = computed(() => this.errors()[DURATION_KEY] ?? []);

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
      if (this.projectGone()) {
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
    const check = checkFormShape(this.name(), this.duration());
    if (!check.valid) {
      this.shapeErrors.set(check.errors);
      this.showFailureSummary();
      return;
    }
    this.shapeErrors.set({});
    this.submitted.emit(check.draft);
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

  protected editDuration(value: string): void {
    this.duration.set(value);
    this.markEdited(DURATION_KEY);
  }

  private markEdited(key: string): void {
    if (key in this.shapeErrors()) {
      this.shapeErrors.set({});
    }
    if (key in this.fieldErrors()) {
      this.fieldEdited.emit(key);
    }
  }

  private showFailureSummary(): void {
    const items = buildSummaryItems(this.errors(), this.formError(), this.formId);
    this.summaryItems.set(items);
    if (items.length > 0) {
      afterNextRender(() => this.summary()?.focus(), { injector: this.injector });
    }
  }
}

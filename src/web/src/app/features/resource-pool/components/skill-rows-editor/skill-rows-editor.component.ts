import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  model,
  output,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { describedByOf, errorIdOf, hintIdOf } from '../../../../shared/ui/field-shell/field-shell';
import { NumberField } from '../../../../shared/ui/number-field/number-field';
import { numberFieldChars } from '../../../../shared/ui/number-field/number-step';
import { SelectField, type SelectOption } from '../../../../shared/ui/select-field/select-field';
import { TextField } from '../../../../shared/ui/text-field/text-field';

/** One skill row while it is being edited: a skill with no proficiency chosen yet is `null`. */
export interface SkillRowDraft {
  readonly name: string;
  readonly proficiency: number | null;
  /** The years as typed; blank means not recorded. */
  readonly years: string;
}

export type SkillRowProperty = 'name' | 'proficiency' | 'yearsOfExperience';

/** The messages to show in one row, already sorted by field. */
export interface SkillRowErrors {
  readonly name: readonly string[];
  readonly proficiency: readonly string[];
  readonly yearsOfExperience: readonly string[];
}

/** Which field of which row (0-based) the user changed. */
export interface SkillRowEdit {
  readonly index: number;
  readonly property: SkillRowProperty;
}

/** Id of a row field, so an error summary can move focus to it. */
export function skillFieldId(idPrefix: string, index: number, property: SkillRowProperty): string {
  return `${idPrefix}-skill-${String(index + 1)}-${property}`;
}

/** Id of the Add skill button, the target of the "Skills" group error. */
export function skillAddButtonId(idPrefix: string): string {
  return `${idPrefix}-skill-add`;
}

interface SkillRowView {
  readonly legend: string;
  readonly removeLabel: string;
  readonly name: string;
  readonly proficiency: string;
  readonly years: string;
  readonly nameId: string;
  readonly proficiencyId: string;
  readonly yearsId: string;
  readonly errors: SkillRowErrors;
}

const NO_ERRORS: SkillRowErrors = { name: [], proficiency: [], yearsOfExperience: [] };

/** One click or arrow key changes a skill's years by this many. */
const YEARS_STEP = 1;

/**
 * The "Skills" group of the team member form: one row per skill (name and proficiency), an Add
 * skill button and a Remove button per row. It owns the focus of its rows: after Add, the new
 * row's Name; after Remove, the Name that took its place, or Add skill when no row is left.
 * It checks nothing: the API's messages come in through `groupErrors` and `rowErrors`.
 */
@Component({
  selector: 'rm-skill-rows-editor',
  imports: [Button, NumberField, SelectField, TextField],
  templateUrl: './skill-rows-editor.component.html',
  styleUrl: './skill-rows-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkillRowsEditorComponent {
  /** Prefix of every field id, unique per form, so ids stay unique in the document. */
  readonly idPrefix = input.required<string>();
  readonly rows = model.required<readonly SkillRowDraft[]>();
  readonly minimumProficiency = input.required<number>();
  readonly maximumProficiency = input.required<number>();
  readonly minimumYears = input.required<number>();
  readonly maximumYears = input.required<number>();
  /** Messages for the group as a whole, such as "Add at least one skill." */
  readonly groupErrors = input<readonly string[]>([]);
  /** Messages per row, by position; a missing entry means no messages. */
  readonly rowErrors = input<readonly SkillRowErrors[]>([]);
  readonly rowAdded = output();
  readonly rowRemoved = output<number>();
  readonly rowEdited = output<SkillRowEdit>();

  private readonly groupId = computed(() => `${this.idPrefix()}-skills`);

  protected readonly addButtonId = computed(() => skillAddButtonId(this.idPrefix()));
  protected readonly hintId = computed(() => hintIdOf(this.groupId()));
  protected readonly errorId = computed(() => errorIdOf(this.groupId()));
  protected readonly describedBy = computed(() =>
    describedByOf(this.groupId(), true, this.groupErrors().length > 0),
  );
  protected readonly yearsStep = YEARS_STEP;
  protected readonly yearsChars = computed(() => numberFieldChars(this.maximumYears(), 0));
  protected readonly options = computed<readonly SelectOption[]>(() => {
    const first = this.minimumProficiency();
    const count = this.maximumProficiency() - first + 1;
    return Array.from({ length: Math.max(count, 0) }, (_, step) => {
      const value = String(first + step);
      return { value, label: value };
    });
  });
  protected readonly rowViews = computed<readonly SkillRowView[]>(() =>
    this.rows().map((row, index) => ({
      legend: `Skill ${String(index + 1)}`,
      removeLabel: `Remove skill ${String(index + 1)}`,
      name: row.name,
      proficiency: row.proficiency === null ? '' : String(row.proficiency),
      years: row.years,
      nameId: skillFieldId(this.idPrefix(), index, 'name'),
      proficiencyId: skillFieldId(this.idPrefix(), index, 'proficiency'),
      yearsId: skillFieldId(this.idPrefix(), index, 'yearsOfExperience'),
      errors: this.rowErrors().at(index) ?? NO_ERRORS,
    })),
  );

  private readonly injector = inject(Injector);
  private readonly nameFields = viewChildren(TextField);
  private readonly addButton = viewChild<string, ElementRef<HTMLButtonElement>>('addButton', {
    read: ElementRef,
  });

  protected addRow(): void {
    this.rows.update((rows) => [...rows, { name: '', proficiency: null, years: '' }]);
    this.rowAdded.emit();
    afterNextRender(
      () => {
        this.nameFields().at(-1)?.focus();
      },
      { injector: this.injector },
    );
  }

  protected removeRow(index: number): void {
    this.rows.update((rows) => rows.filter((_, position) => position !== index));
    this.rowRemoved.emit(index);
    afterNextRender(
      () => {
        this.focusAfterRemoval(index);
      },
      { injector: this.injector },
    );
  }

  protected editName(index: number, name: string): void {
    this.changeRow(index, { name });
    this.rowEdited.emit({ index, property: 'name' });
  }

  protected editProficiency(index: number, value: string): void {
    this.changeRow(index, { proficiency: value === '' ? null : Number(value) });
    this.rowEdited.emit({ index, property: 'proficiency' });
  }

  protected editYears(index: number, years: string): void {
    this.changeRow(index, { years });
    this.rowEdited.emit({ index, property: 'yearsOfExperience' });
  }

  private changeRow(index: number, change: Partial<SkillRowDraft>): void {
    this.rows.update((rows) =>
      rows.map((row, position) => (position === index ? { ...row, ...change } : row)),
    );
  }

  private focusAfterRemoval(removedIndex: number): void {
    const fields = this.nameFields();
    if (fields.length === 0) {
      this.addButton()?.nativeElement.focus();
      return;
    }
    fields[Math.min(removedIndex, fields.length - 1)]?.focus();
  }
}

import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Id of a field's label, for a control that names itself with `aria-labelledby`. */
export function labelIdOf(fieldId: string): string {
  return `${fieldId}-label`;
}

/** Id of a field's hint text, for the control's `aria-describedby`. */
export function hintIdOf(fieldId: string): string {
  return `${fieldId}-hint`;
}

/** Id of a field's error block, for the control's `aria-describedby`. */
export function errorIdOf(fieldId: string): string {
  return `${fieldId}-error`;
}

/** The `aria-describedby` value for a control: the hint id, then the error id, when present. */
export function describedByOf(
  fieldId: string,
  hasHint: boolean,
  hasErrors: boolean,
): string | null {
  const ids = [hasHint ? hintIdOf(fieldId) : null, hasErrors ? errorIdOf(fieldId) : null].filter(
    (id) => id !== null,
  );
  return ids.length > 0 ? ids.join(' ') : null;
}

/**
 * The frame every form field shares: label, optional hint, errors above the control, then the
 * projected native control. The text, number, select and combobox fields are built on it.
 */
@Component({
  selector: 'rm-field-shell',
  templateUrl: './field-shell.html',
  styleUrl: './field-shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FieldShell {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  /** Set to false when the control is not labelable (a `div` combobox): the label drops `for`. */
  readonly labelFor = input(true);

  protected readonly labelId = computed(() => labelIdOf(this.fieldId()));
  protected readonly hintId = computed(() => hintIdOf(this.fieldId()));
  protected readonly errorId = computed(() => errorIdOf(this.fieldId()));
}

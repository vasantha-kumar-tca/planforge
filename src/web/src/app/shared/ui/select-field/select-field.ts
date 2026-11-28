import {
  ChangeDetectionStrategy,
  Component,
  computed,
  type ElementRef,
  input,
  model,
  viewChild,
} from '@angular/core';
import { describedByOf, FieldShell } from '../field-shell/field-shell';

export interface SelectOption {
  readonly value: string;
  readonly label: string;
}

/** A labelled native `<select>`; `value` is the chosen option's value, "" for the placeholder. */
@Component({
  selector: 'rm-select-field',
  imports: [FieldShell],
  templateUrl: './select-field.html',
  styleUrl: './select-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SelectField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  readonly options = input.required<readonly SelectOption[]>();
  /** Text of a first option with an empty value, for example "Select". Omit when there is a default. */
  readonly placeholder = input<string | null>(null);
  readonly value = model('');

  private readonly control = viewChild.required<ElementRef<HTMLSelectElement>>('control');

  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() =>
    describedByOf(this.fieldId(), this.hint() !== null, this.invalid()),
  );

  /** Moves keyboard focus to the select, for an error summary or a form. */
  focus(): void {
    this.control().nativeElement.focus();
  }
}

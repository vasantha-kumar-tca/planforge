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

/** A labelled single-line text input with an optional hint and its error messages. */
@Component({
  selector: 'rm-text-field',
  imports: [FieldShell],
  templateUrl: './text-field.html',
  styleUrl: './text-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  /** The native `autocomplete` token, for example "off". */
  readonly autocomplete = input<string | null>(null);
  /** The id of a `<datalist>` that offers existing values; free text is still allowed. */
  readonly listId = input<string | null>(null);
  /** Set to false to turn browser spell checking off, for names that are not words. */
  readonly spellcheck = input(true);
  readonly value = model('');

  private readonly control = viewChild.required<ElementRef<HTMLInputElement>>('control');

  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() =>
    describedByOf(this.fieldId(), this.hint() !== null, this.invalid()),
  );

  /** Moves keyboard focus to the input, for an error summary or a form. */
  focus(): void {
    this.control().nativeElement.focus();
  }
}

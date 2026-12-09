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

/** A labelled multi-line text input with an optional hint and its error messages. */
@Component({
  selector: 'rm-text-area-field',
  imports: [FieldShell],
  templateUrl: './text-area-field.html',
  styleUrl: './text-area-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextAreaField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  readonly rows = input(8);
  /** The text can be selected and read but not changed; the field stays focusable. */
  readonly readOnly = input(false);
  /** The field is unavailable and leaves the tab order. */
  readonly disabled = input(false);
  /** The most characters the field takes; null means no limit. */
  readonly maxLength = input<number | null>(null);
  readonly value = model('');

  private readonly control = viewChild.required<ElementRef<HTMLTextAreaElement>>('control');

  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() =>
    describedByOf(this.fieldId(), this.hint() !== null, this.invalid()),
  );

  /** Moves keyboard focus to the text area, for an error summary or a form. */
  focus(): void {
    this.control().nativeElement.focus();
  }
}

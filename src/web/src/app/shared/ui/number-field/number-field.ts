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

/**
 * A labelled numeric input. It is a text input with an `inputmode` (decimal by default), not
 * `type="number"` (which changes the value on mouse-wheel scroll and reads badly in screen
 * readers). It holds the text as typed; the owning form converts and validates it.
 */
@Component({
  selector: 'rm-number-field',
  imports: [FieldShell],
  templateUrl: './number-field.html',
  styleUrl: './number-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NumberField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  /** The on-screen keyboard: `numeric` for whole numbers, `decimal` (default) for fractions. */
  readonly inputMode = input<'decimal' | 'numeric'>('decimal');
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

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
import { IconButton } from '../icon-button/icon-button';
import { Icon } from '../icon/icon';
import { parseNumberText, stepNumber, type StepDirection } from './number-step';

/** Fewest characters a field is sized for, so the text never hides behind the buttons. */
const MINIMUM_CHARS = 2;

/**
 * A labelled numeric input. It is a text input with an `inputmode` (decimal by default), not
 * `type="number"` (which changes the value on mouse-wheel scroll and reads badly in screen
 * readers). It holds the text as typed; the owning form converts and validates it.
 *
 * It is as wide as its largest value (`chars`), and has a − button at its left end and a +
 * button at its right end, plus ArrowUp / ArrowDown, that step by `step` within `min` and `max`.
 * Typing stays free: the limits only bound stepping.
 */
@Component({
  selector: 'rm-number-field',
  imports: [FieldShell, Icon, IconButton],
  templateUrl: './number-field.html',
  styleUrl: './number-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[style.--number-field-chars]': 'charCount()' },
})
export class NumberField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  /** The on-screen keyboard: `numeric` for whole numbers, `decimal` (default) for fractions. */
  readonly inputMode = input<'decimal' | 'numeric'>('decimal');
  /** The widest expected value, in characters (at least 2); the field is only this wide. */
  readonly chars = input(6);
  /** Lower bound for stepping and `aria-valuemin`. */
  readonly min = input<number | null>(null);
  /** Upper bound for stepping and `aria-valuemax`. */
  readonly max = input<number | null>(null);
  /** What one click or arrow key adds or subtracts; above 0. */
  readonly step = input(1);
  /** The input is read-only, both buttons are disabled and the arrow keys do nothing. */
  readonly readonly = input(false);
  readonly value = model('');

  private readonly control = viewChild.required<ElementRef<HTMLInputElement>>('control');

  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() =>
    describedByOf(this.fieldId(), this.hint() !== null, this.invalid()),
  );
  protected readonly charCount = computed(() => Math.max(this.chars(), MINIMUM_CHARS));
  protected readonly valueNow = computed(() => parseNumberText(this.value()));
  protected readonly decreaseLabel = computed(() => `Decrease ${lowerFirst(this.label())}`);
  protected readonly increaseLabel = computed(() => `Increase ${lowerFirst(this.label())}`);
  protected readonly decreaseDisabled = computed(() => {
    const now = this.valueNow();
    const min = this.min();
    return this.readonly() || (now !== null && min !== null && now <= min);
  });
  protected readonly increaseDisabled = computed(() => {
    const now = this.valueNow();
    const max = this.max();
    return this.readonly() || (now !== null && max !== null && now >= max);
  });

  /** Moves keyboard focus to the input, for an error summary or a form; `select` also selects it. */
  focus(select = false): void {
    const input = this.control().nativeElement;
    input.focus();
    if (select) {
      input.select();
    }
  }

  protected stepBy(direction: StepDirection): void {
    if (this.readonly()) {
      return;
    }
    this.value.set(
      stepNumber(this.value(), direction, {
        min: this.min(),
        max: this.max(),
        step: this.step(),
      }),
    );
  }

  protected stepOnArrow(event: Event, direction: StepDirection): void {
    if (this.readonly()) {
      return;
    }
    event.preventDefault();
    this.stepBy(direction);
  }
}

function lowerFirst(text: string): string {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

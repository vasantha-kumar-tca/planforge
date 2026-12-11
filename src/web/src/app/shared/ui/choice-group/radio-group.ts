import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  model,
} from '@angular/core';
import { nextUniqueId } from '../unique-id';
import { type ChoiceOption } from './choice-option';

/**
 * Pick one of a few options, each with an explanation: native radios in a `fieldset` with a
 * `legend` (design system, "Choice group"). The browser provides the keyboard behaviour: Tab
 * enters the group on the checked radio, arrow keys move and select.
 *
 * Content projected into the group is shown directly under the option whose value is
 * `nestedFor`, for example the checkboxes that belong to one radio. It follows that radio in DOM
 * order.
 */
@Component({
  selector: 'rm-radio-group',
  templateUrl: './radio-group.html',
  styleUrl: './radio-group.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RadioGroup {
  readonly legend = input.required<string>();
  readonly options = input.required<readonly ChoiceOption[]>();
  readonly errors = input<readonly string[]>([]);
  /** The value of the option after which the projected content is shown, or null for none. */
  readonly nestedFor = input<string | null>(null);
  /** The chosen option's value; changes only when the user picks another option. */
  readonly value = model('');

  protected readonly groupId = nextUniqueId('rm-radio-group');
  protected readonly errorId = `${this.groupId}-error`;
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly rows = computed(() =>
    this.options().map((option, index) => ({
      option,
      inputId: `${this.groupId}-${String(index)}`,
      hintId: `${this.groupId}-${String(index)}-hint`,
      hasHint: (option.hint ?? '') !== '',
    })),
  );

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Moves keyboard focus to the checked radio, for a dialog that opens on it. */
  focusChecked(): void {
    this.host.nativeElement.querySelector<HTMLInputElement>('input[type="radio"]:checked')?.focus();
  }
}

import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { nextUniqueId } from '../unique-id';
import { type ChoiceOption } from './choice-option';

/**
 * Pick several items from a short list: native checkboxes in a `fieldset` with a `legend`
 * (design system, "Choice group"). `legendHidden` keeps the legend for assistive technology only,
 * for a list whose heading is already visible, such as the teams under the Teams radio.
 */
@Component({
  selector: 'rm-checkbox-list',
  templateUrl: './checkbox-list.html',
  styleUrl: './checkbox-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CheckboxList {
  readonly legend = input.required<string>();
  readonly legendHidden = input(false);
  readonly options = input.required<readonly ChoiceOption[]>();
  readonly errors = input<readonly string[]>([]);
  /** The values of the checked options. */
  readonly values = model<readonly string[]>([]);

  protected readonly groupId = nextUniqueId('rm-checkbox-list');
  protected readonly errorId = `${this.groupId}-error`;
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly rows = computed(() =>
    this.options().map((option, index) => ({
      option,
      inputId: `${this.groupId}-${String(index)}`,
      hintId: `${this.groupId}-${String(index)}-hint`,
      hasHint: (option.hint ?? '') !== '',
      checked: this.values().includes(option.value),
    })),
  );

  protected onChange(value: string, event: Event): void {
    const others = this.values().filter((candidate) => candidate !== value);
    const checked = event.target instanceof HTMLInputElement && event.target.checked;
    this.values.set(checked ? [...others, value] : others);
  }
}

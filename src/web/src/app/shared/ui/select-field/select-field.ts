import { Combobox, ComboboxPopup, ComboboxWidget } from '@angular/aria/combobox';
import { Listbox, Option } from '@angular/aria/listbox';
import { CdkConnectedOverlay } from '@angular/cdk/overlay';
import {
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  linkedSignal,
  model,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { describedByOf, FieldShell, labelIdOf } from '../field-shell/field-shell';
import { Icon } from '../icon/icon';
import { OPTION_LIST_POSITIONS } from '../option-list/option-list-positions';

export interface SelectOption {
  readonly value: string;
  readonly label: string;
}

/** Keys that move through the list; the browser must not also scroll the page for them. */
const LIST_KEYS = new Set(['ArrowUp', 'ArrowDown', 'Home', 'End', 'PageUp', 'PageDown', ' ']);

/**
 * A labelled, themed select: a select-only combobox that opens an option list (ARIA 1.2 and the
 * APG "select-only combobox" pattern, built on Angular Aria and the CDK overlay, ADR 0045).
 * `value` is the chosen option's value, "" for the placeholder, and changes only when the user
 * commits a different option.
 */
@Component({
  selector: 'rm-select-field',
  imports: [
    CdkConnectedOverlay,
    Combobox,
    ComboboxPopup,
    ComboboxWidget,
    FieldShell,
    Icon,
    Listbox,
    Option,
  ],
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

  private readonly control = viewChild.required<ElementRef<HTMLElement>>('control');
  private readonly overlay = viewChild.required(CdkConnectedOverlay);
  private readonly listbox = viewChild(Listbox);
  private readonly optionDirectives = viewChildren(Option);
  private readonly pendingIndex = signal<number | null>(null);

  protected readonly popupExpanded = signal(false);
  protected readonly positions = OPTION_LIST_POSITIONS;
  protected readonly labelId = computed(() => labelIdOf(this.fieldId()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() =>
    describedByOf(this.fieldId(), this.hint() !== null, this.invalid()),
  );
  protected readonly choices = computed<readonly SelectOption[]>(() => {
    const placeholder = this.placeholder();
    return placeholder === null
      ? this.options()
      : [{ value: '', label: placeholder }, ...this.options()];
  });
  protected readonly chosen = computed(() =>
    this.choices().find((option) => option.value === this.value()),
  );
  protected readonly showsPlaceholder = computed(
    () => this.placeholder() !== null && this.value() === '',
  );
  private readonly selectedValues = computed(() =>
    this.chosen() === undefined ? [] : [this.value()],
  );

  /** The listbox's own selection: the committed value, restored when a commit changes nothing. */
  protected readonly listboxValue = linkedSignal(() => this.selectedValues());

  constructor() {
    this.stopEscapeAtTheField();
    this.focusOnLabelClick();
    afterRenderEffect(() => {
      const listbox = this.listbox();
      if (listbox === undefined) {
        return;
      }
      const rendered = this.optionDirectives().length;
      // The list grew from empty to full: measure again so the overlay can flip above the field.
      this.overlay().overlayRef.updatePosition();
      const index = this.pendingIndex();
      if (index !== null && rendered === this.choices().length) {
        listbox.gotoIndex(index);
        this.pendingIndex.set(null);
      }
      listbox.scrollActiveItemIntoView();
    });
  }

  /** Moves keyboard focus to the select, for an error summary or a form. */
  focus(): void {
    this.control().nativeElement.focus();
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (LIST_KEYS.has(event.key)) {
      event.preventDefault();
    }
    if (this.popupExpanded()) {
      this.onKeydownWhileOpen(event);
    } else {
      this.onKeydownWhileClosed(event);
    }
  }

  protected onListboxValueChange(values: readonly string[]): void {
    const chosen = values.at(0);
    if (chosen !== undefined && chosen !== this.value()) {
      this.value.set(chosen);
    }
    this.listboxValue.set(this.selectedValues());
    this.popupExpanded.set(false);
    this.focus();
  }

  private onKeydownWhileClosed(event: KeyboardEvent): void {
    if (event.altKey && event.key === 'ArrowDown') {
      this.popupExpanded.set(true);
    } else if (event.key === 'ArrowUp') {
      this.popupExpanded.set(true);
    } else if (event.key === 'Home') {
      this.openAt(0);
    } else if (event.key === 'End') {
      this.openAt(this.choices().length - 1);
    } else if (isTypeAheadKey(event)) {
      this.openAt(this.firstChoiceStartingWith(event.key));
    }
  }

  private onKeydownWhileOpen(event: KeyboardEvent): void {
    if (event.key === 'Tab') {
      this.popupExpanded.set(false);
    } else if (event.altKey && event.key === 'ArrowUp') {
      const active = this.optionDirectives().find((option) => option.active());
      if (active !== undefined) {
        this.onListboxValueChange([active.value()]);
      }
    }
  }

  private openAt(index: number | null): void {
    this.pendingIndex.set(index);
    this.popupExpanded.set(true);
  }

  private firstChoiceStartingWith(character: string): number | null {
    const prefix = character.toLowerCase();
    const index = this.choices().findIndex((option) =>
      option.label.toLowerCase().startsWith(prefix),
    );
    return index === -1 ? null : index;
  }

  /** Escape closes the list and goes no further, so a host dialog stays open (capture phase). */
  /** A label cannot point at a `div` combobox with `for`, so a click on it focuses the control. */
  private focusOnLabelClick(): void {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const onClick = (event: MouseEvent): void => {
      if (event.target instanceof HTMLLabelElement) {
        this.focus();
      }
    };
    host.addEventListener('click', onClick);
    inject(DestroyRef).onDestroy(() => {
      host.removeEventListener('click', onClick);
    });
  }

  private stopEscapeAtTheField(): void {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const onEscape = (event: KeyboardEvent): void => {
      if (event.key === 'Escape' && this.popupExpanded()) {
        event.preventDefault();
        event.stopPropagation();
        this.popupExpanded.set(false);
      }
    };
    host.addEventListener('keydown', onEscape, { capture: true });
    inject(DestroyRef).onDestroy(() => {
      host.removeEventListener('keydown', onEscape, { capture: true });
    });
  }
}

function isTypeAheadKey(event: KeyboardEvent): boolean {
  return (
    event.key.length === 1 && event.key !== ' ' && !event.ctrlKey && !event.metaKey && !event.altKey
  );
}

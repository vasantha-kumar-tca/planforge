import { Combobox, ComboboxPopup, ComboboxWidget } from '@angular/aria/combobox';
import { Listbox, Option } from '@angular/aria/listbox';
import { CdkConnectedOverlay } from '@angular/cdk/overlay';
import {
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  model,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { describedByOf, FieldShell } from '../field-shell/field-shell';
import { Icon } from '../icon/icon';
import { OPTION_LIST_POSITIONS } from '../option-list/option-list-positions';
import { matchingSuggestions } from './matching-suggestions';

/**
 * A labelled text input that suggests values from a list and keeps free text ("pick or type").
 * An editable combobox with list autocomplete and manual selection (ARIA 1.2, APG), built on
 * Angular Aria and the CDK overlay (ADR 0045). `value` is the text: it changes on every
 * keystroke and when a suggestion is picked. Without `suggestions` it is a plain text field.
 */
@Component({
  selector: 'rm-combobox-field',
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
  templateUrl: './combobox-field.html',
  styleUrl: './combobox-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ComboboxField {
  readonly fieldId = input.required<string>();
  readonly label = input.required<string>();
  readonly hint = input<string | null>(null);
  readonly errors = input<readonly string[]>([]);
  /** The values to offer, each once; free text is still allowed. */
  readonly suggestions = input<readonly string[]>([]);
  /** Set to false to turn browser spell checking off, for names that are not words. */
  readonly spellcheck = input(true);
  /** The line shown instead of options when nothing matches the typed text. */
  readonly noMatchText = input('No matches. What you typed is kept.');
  readonly value = model('');

  private readonly control = viewChild.required<ElementRef<HTMLInputElement>>('control');
  private readonly overlay = viewChild(CdkConnectedOverlay);
  private readonly listbox = viewChild(Listbox);
  private readonly optionDirectives = viewChildren(Option);
  /** The option the list should move to once it is rendered; null leaves the default. */
  private readonly pendingIndex = signal<number | null>(null);

  protected readonly popupExpanded = signal(false);
  /** True once the user moved onto an option with the arrow keys since the list last changed. */
  protected readonly navigated = signal(false);
  protected readonly positions = OPTION_LIST_POSITIONS;
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() =>
    describedByOf(this.fieldId(), this.hint() !== null, this.invalid()),
  );
  protected readonly hasSuggestions = computed(() => this.suggestions().length > 0);
  protected readonly matches = computed(() =>
    matchingSuggestions(this.suggestions(), this.value()),
  );
  /** The picked suggestion is shown as selected while the text still equals it. */
  protected readonly listboxValue = computed(() =>
    this.suggestions().includes(this.value()) ? [this.value()] : [],
  );
  protected readonly status = computed(() => {
    if (!this.popupExpanded()) {
      return '';
    }
    const count = this.matches().length;
    if (count === 0) {
      return this.noMatchText();
    }
    return count === 1 ? '1 suggestion' : `${String(count)} suggestions`;
  });

  constructor() {
    this.handleKeysBeforeTheCombobox();
    effect(() => {
      if (!this.hasSuggestions() && this.popupExpanded()) {
        this.popupExpanded.set(false);
      }
    });
    afterRenderEffect(() => {
      const listbox = this.listbox();
      if (listbox === undefined) {
        return;
      }
      const rendered = this.optionDirectives().length;
      // The list grew from empty to full: measure again so the overlay can flip above the field.
      this.overlay()?.overlayRef.updatePosition();
      const index = this.pendingIndex();
      if (index !== null && rendered === this.matches().length) {
        listbox.gotoIndex(index);
        this.pendingIndex.set(null);
      }
      listbox.scrollActiveItemIntoView();
    });
  }

  /** Moves keyboard focus to the input, for an error summary or a form. */
  focus(): void {
    this.control().nativeElement.focus();
  }

  protected onInput(): void {
    this.navigated.set(false);
  }

  protected showSuggestions(): void {
    this.focus();
    this.navigated.set(false);
    this.popupExpanded.set(this.hasSuggestions());
  }

  protected onListboxValueChange(): void {
    const picked: unknown = this.optionDirectives()
      .find((option) => option.active())
      ?.value();
    if (typeof picked === 'string') {
      this.value.set(picked);
    }
    this.popupExpanded.set(false);
    this.focus();
  }

  private openAt(index: number | null): void {
    this.navigated.set(index !== null);
    this.pendingIndex.set(index);
    this.popupExpanded.set(this.hasSuggestions());
  }

  /**
   * Keys the combobox directive would handle differently from the APG pattern are decided here,
   * in the capture phase, before the directive sees them: the list opens and moves by arrow
   * keys only, Home and End move the caret, Escape closes the list and stops there (so a host
   * dialog stays open), and Enter submits the form unless the user moved onto an option.
   */
  private handleKeysBeforeTheCombobox(): void {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const onKeydown = (event: KeyboardEvent): void => {
      if (!this.hasSuggestions() || event.target !== this.control().nativeElement) {
        return;
      }
      if (event.key === 'Escape' && this.popupExpanded()) {
        this.takeOver(event, () => {
          this.popupExpanded.set(false);
        });
      } else if (event.key === 'Tab') {
        this.popupExpanded.set(false);
      } else if (event.key === 'Home' || event.key === 'End') {
        event.stopPropagation();
      } else if (event.key === 'Enter') {
        this.handleEnter(event);
      } else {
        this.handleArrows(event);
      }
    };
    host.addEventListener('keydown', onKeydown, { capture: true });
    inject(DestroyRef).onDestroy(() => {
      host.removeEventListener('keydown', onKeydown, { capture: true });
    });
  }

  private handleEnter(event: KeyboardEvent): void {
    if (!this.popupExpanded()) {
      return;
    }
    if (this.navigated()) {
      event.preventDefault();
    } else {
      event.stopPropagation();
      this.popupExpanded.set(false);
    }
  }

  private handleArrows(event: KeyboardEvent): void {
    const down = event.key === 'ArrowDown';
    if (!down && event.key !== 'ArrowUp') {
      return;
    }
    if (event.altKey) {
      this.takeOver(event, () => {
        this.navigated.set(false);
        this.popupExpanded.set(down && this.hasSuggestions());
      });
    } else if (!this.popupExpanded() || !this.navigated()) {
      this.takeOver(event, () => {
        this.openAt(this.firstIndexToVisit(down));
      });
    }
  }

  /** Where an arrow key lands when it opens the list; nowhere when nothing matches, so Enter still submits. */
  private firstIndexToVisit(down: boolean): number | null {
    const count = this.matches().length;
    if (count === 0) {
      return null;
    }
    return down ? 0 : count - 1;
  }

  private takeOver(event: KeyboardEvent, action: () => void): void {
    event.preventDefault();
    event.stopPropagation();
    action();
  }
}

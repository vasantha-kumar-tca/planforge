import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { TextAreaField } from '../../../../shared/ui/text-area-field/text-area-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';

const EMPTY_PASTE_MESSAGE = 'Paste the requirements text first.';

/**
 * The Paste text panel's form. Its only check is that something was pasted; the text is sent
 * exactly as typed. The page clears the box by raising `clearSignal` after the API accepted it.
 */
@Component({
  selector: 'rm-paste-text-form',
  imports: [Button, TextAreaField],
  templateUrl: './paste-text-form.component.html',
  styleUrl: './paste-text-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasteTextFormComponent {
  /** The API's message for text it refused, or null. */
  readonly error = input<string | null>(null);
  readonly submitting = input(false);
  /** Changes each time the page wants the box emptied (the text was accepted). */
  readonly clearSignal = input(0);
  readonly submitted = output<string>();
  readonly edited = output();

  protected readonly fieldId = nextUniqueId('rm-paste-text');
  protected readonly text = signal('');
  private readonly emptyError = linkedSignal<string | null>(() => {
    this.clearSignal();
    return null;
  });
  protected readonly errors = computed(() => {
    const message = this.emptyError() ?? this.error();
    return message === null ? [] : [message];
  });

  private readonly field = viewChild.required(TextAreaField);

  constructor() {
    effect(() => {
      this.clearSignal();
      this.text.set('');
    });
  }

  /** Moves keyboard focus into the text area. */
  focus(): void {
    this.field().focus();
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.submitting()) {
      return;
    }
    if (this.text().trim() === '') {
      this.emptyError.set(EMPTY_PASTE_MESSAGE);
      this.focus();
      return;
    }
    this.submitted.emit(this.text());
  }

  protected edit(value: string): void {
    this.text.set(value);
    this.emptyError.set(null);
    this.edited.emit();
  }
}

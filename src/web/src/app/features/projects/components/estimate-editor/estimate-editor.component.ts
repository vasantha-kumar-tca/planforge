import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { type TaskRowView } from '../../data-access/task-row-view';
import { parseEstimateInput } from './estimate-input';

/**
 * The hours editor in the Hours fact of a task's dialog: a labelled field, Save and Cancel.
 * Text that is not a number is refused here; the API decides everything else and its message
 * arrives as `fieldError`. Enter saves, Escape cancels; both are ignored while `saving`.
 */
@Component({
  selector: 'rm-estimate-editor',
  imports: [Button],
  templateUrl: './estimate-editor.component.html',
  styleUrl: './estimate-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstimateEditorComponent {
  readonly task = input.required<TaskRowView>();
  /** The largest estimate the API accepts (`policy.maxTaskHours`), shown in the hint only. */
  readonly maxTaskHours = input.required<number>();
  readonly saving = input(false);
  /** The API's message for the field, shown under it. */
  readonly fieldError = input<string | null>(null);
  readonly saved = output<number>();
  readonly cancelled = output();

  /** What the user typed, as text; starts at the task's current estimate. */
  protected readonly draft = linkedSignal(() => String(this.task().estimatedHours));
  /** A message from the check before sending, else the API's message. */
  private readonly draftError = signal<string | null>(null);
  protected readonly shownError = computed(() => this.draftError() ?? this.fieldError());
  protected readonly hint = computed(
    () => `Enter hours above 0, up to ${String(this.maxTaskHours())}.`,
  );
  protected readonly describedBy = computed(() =>
    this.shownError() === null ? 'hours-hint' : 'hours-hint hours-error',
  );

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  constructor() {
    afterNextRender(() => {
      const field = this.field();
      field?.focus();
      field?.select();
    });
  }

  /** Moves keyboard focus back to the field, where its message is read through `aria-describedby`. */
  focusField(): void {
    this.field()?.focus();
  }

  protected typed(text: string): void {
    this.draft.set(text);
    this.draftError.set(null);
  }

  protected save(): void {
    if (this.saving()) {
      return;
    }
    const input = parseEstimateInput(this.draft());
    if (input.error === null) {
      this.saved.emit(input.hours);
    } else {
      this.draftError.set(input.error);
      this.focusField();
    }
  }

  /** Escape cancels the editor only; preventing the key keeps an enclosing dialog open. */
  protected cancelOnEscape(event: Event): void {
    event.preventDefault();
    this.cancel();
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }

  private field(): HTMLInputElement | null {
    return this.host.nativeElement.querySelector<HTMLInputElement>('#hours-field');
  }
}

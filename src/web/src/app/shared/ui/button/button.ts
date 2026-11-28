import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  input,
} from '@angular/core';

export type ButtonVariant = 'primary' | 'secondary' | 'danger' | 'quiet';
export type ButtonSize = 'standard' | 'compact';

/**
 * The design-system button, applied to a native `<button>`: `<button rmButton type="button">`.
 *
 * While `busy` the button shows `busyLabel` and a spinner, sets `aria-disabled="true"` and ignores
 * activation. It is not `disabled`, because a disabled button drops keyboard focus to `<body>`.
 */
@Component({
  selector: 'button[rmButton]',
  templateUrl: './button.html',
  styleUrl: './button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.aria-disabled]': 'busy() ? "true" : null',
  },
})
export class Button {
  readonly variant = input<ButtonVariant>('secondary');
  readonly size = input<ButtonSize>('standard');
  readonly busy = input(false);
  /** Text shown instead of the content while busy, for example "Saving…". */
  readonly busyLabel = input<string | null>(null);

  protected readonly classes = computed(() => `rm-button ${this.variant()} ${this.size()}`);
  protected readonly showBusyLabel = computed(() => this.busy() && this.busyLabel() !== null);

  constructor() {
    // A capture listener runs before the owner's own click handler on the same element, which a
    // host listener would not (the owner's listener is registered first).
    const element = inject<ElementRef<HTMLButtonElement>>(ElementRef).nativeElement;
    const ignoreWhenBusy = (event: Event): void => {
      if (this.busy()) {
        event.preventDefault();
        event.stopImmediatePropagation();
      }
    };
    element.addEventListener('click', ignoreWhenBusy, { capture: true });
    inject(DestroyRef).onDestroy(() => {
      element.removeEventListener('click', ignoreWhenBusy, { capture: true });
    });
  }
}

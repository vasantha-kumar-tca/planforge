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
 * activation. While `unavailable` it looks disabled (no spinner), sets `aria-disabled="true"` and
 * ignores activation. Neither is `disabled`, because a disabled button drops keyboard focus to
 * `<body>`.
 */
@Component({
  selector: 'button[rmButton]',
  templateUrl: './button.html',
  styleUrl: './button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.aria-disabled]': 'inactive() ? "true" : null',
  },
})
export class Button {
  readonly variant = input<ButtonVariant>('secondary');
  readonly size = input<ButtonSize>('standard');
  readonly busy = input(false);
  /** Text shown instead of the content while busy, for example "Saving…". */
  readonly busyLabel = input<string | null>(null);
  /** The action is not available right now: disabled look, no spinner, still focusable. */
  readonly unavailable = input(false);

  protected readonly inactive = computed(() => this.busy() || this.unavailable());
  protected readonly classes = computed(() => {
    const unavailable = this.unavailable() && !this.busy() ? ' unavailable' : '';
    return `rm-button ${this.variant()} ${this.size()}${unavailable}`;
  });
  protected readonly showBusyLabel = computed(() => this.busy() && this.busyLabel() !== null);

  constructor() {
    // A capture listener runs before the owner's own click handler on the same element, which a
    // host listener would not (the owner's listener is registered first).
    const element = inject<ElementRef<HTMLButtonElement>>(ElementRef).nativeElement;
    const ignoreWhenInactive = (event: Event): void => {
      if (this.inactive()) {
        event.preventDefault();
        event.stopImmediatePropagation();
      }
    };
    element.addEventListener('click', ignoreWhenInactive, { capture: true });
    inject(DestroyRef).onDestroy(() => {
      element.removeEventListener('click', ignoreWhenInactive, { capture: true });
    });
  }
}

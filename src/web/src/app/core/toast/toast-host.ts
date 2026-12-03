import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Toast } from '../../shared/ui/toast/toast';
import { ToastService } from './toast.service';

/**
 * Shows the current toast and keeps it readable: the timer is paused while the pointer or focus
 * is on it and while the tab is hidden, and Escape closes it. Rendered once by the app shell after
 * `<main>`, so Tab from the end of a page reaches the toast's buttons. Focus never moves to a
 * toast; it moves only when the user closes a toast that holds focus.
 */
@Component({
  selector: 'rm-toast-host',
  imports: [Toast],
  templateUrl: './toast-host.html',
  styleUrl: './toast-host.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:keydown.escape)': 'onEscape($event)',
    '(document:visibilitychange)': 'tabVisibilityChanged()',
  },
})
export class ToastHost {
  private readonly toasts = inject(ToastService);
  private readonly document = inject(DOCUMENT);
  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');

  private readonly pointerOver = signal(false);
  private readonly focusInside = signal(false);
  private readonly tabHidden = signal(this.document.visibilityState === 'hidden');
  private readonly held = computed(
    () => this.pointerOver() || this.focusInside() || this.tabHidden(),
  );

  protected readonly toast = this.toasts.toast;
  protected readonly actionLabel = computed(() => this.toast()?.action?.label ?? null);

  constructor() {
    // A toast that is gone cannot be hovered or hold focus any more.
    effect(() => {
      if (this.toast() === null) {
        this.pointerOver.set(false);
        this.focusInside.set(false);
      }
    });
    effect(() => {
      if (this.held()) {
        this.toasts.pause();
      } else {
        this.toasts.resume();
      }
    });
  }

  protected pointerChanged(over: boolean): void {
    this.pointerOver.set(over);
  }

  protected focusChanged(inside: boolean): void {
    this.focusInside.set(inside);
  }

  protected tabVisibilityChanged(): void {
    this.tabHidden.set(this.document.visibilityState === 'hidden');
  }

  protected close(): void {
    const current = this.toast();
    if (current === null) {
      return;
    }
    const hadFocus = this.panel()?.nativeElement.contains(this.document.activeElement) === true;
    this.toasts.dismiss(current.id);
    if (hadFocus) {
      this.document.getElementById('main-content')?.focus();
    }
  }

  protected runAction(): void {
    const action = this.toast()?.action;
    this.close();
    action?.run();
  }

  /** Escape closes the toast unless something else already used it (a menu, a dialog). */
  protected onEscape(event: Event): void {
    if (event.defaultPrevented || this.document.querySelector('dialog[open]') !== null) {
      return;
    }
    this.close();
  }
}

import { Injectable, inject, signal } from '@angular/core';
import { ToastService } from '../../../core/toast/toast.service';

/**
 * The outcome of the last action on the Resource Pool screens ("Added Mei Lin", "Confirmed the alias
 * group"), shared by the member store and the skill alias store so a new outcome always replaces
 * the old one. `show` floats it as a toast and keeps the text in `message`, which the page puts
 * in its polite status region (the toast itself is not a live region). Provided by the feature route.
 */
@Injectable()
export class ResourcePoolStatusStore {
  private readonly toast = inject(ToastService);
  private readonly current = signal<string | null>(null);

  readonly message = this.current.asReadonly();

  show(text: string): void {
    this.current.set(text);
    this.toast.show(text);
  }

  /** Says something in the status region without a toast, for a change the user can already see. */
  announce(text: string): void {
    this.current.set(text);
  }

  clear(): void {
    this.current.set(null);
  }
}

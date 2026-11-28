import { Injectable, signal } from '@angular/core';

/**
 * The one status line of the Resource Pool screen ("Added Mei Lin", "Confirmed the alias group"),
 * shared by the member store and the skill alias store so a new outcome always replaces the old one.
 * Provided by the feature route.
 */
@Injectable()
export class ResourcePoolStatusStore {
  private readonly current = signal<string | null>(null);

  readonly message = this.current.asReadonly();

  show(text: string): void {
    this.current.set(text);
  }

  clear(): void {
    this.current.set(null);
  }
}

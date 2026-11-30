import { ChangeDetectionStrategy, Component, type ElementRef, viewChild } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

interface NavLink {
  readonly label: string;
  readonly path: string;
}

/**
 * The frame around every routed page: skip link, product name, main navigation and the
 * `<main>` landmark. Each page owns its `h1`, so the product name is plain text.
 */
@Component({
  selector: 'rm-app-shell',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppShell {
  protected readonly links: readonly NavLink[] = [
    { label: 'Resource pool', path: '/resource-pool' },
    { label: 'Skills', path: '/skills' },
    { label: 'Projects', path: '/projects' },
  ];

  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');

  /** A plain `#fragment` link would be resolved against `<base href>` and reload the route. */
  protected skipToMain(event: Event): void {
    event.preventDefault();
    this.main().nativeElement.focus();
  }
}

import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  effect,
  signal,
  viewChild,
} from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ToastHost } from '../../toast/toast-host';
import { Icon } from '../../../shared/ui/icon/icon';
import { DESKTOP_QUERY, MEDIUM_AND_UP_QUERY, matchesMedia } from '../../../shared/ui/media-query';
import { nextUniqueId } from '../../../shared/ui/unique-id';
import { ThemeToggleComponent } from '../../theme/theme-toggle/theme-toggle.component';
import { SidebarNav, type SidebarVariant } from '../sidebar-nav/sidebar-nav';

/**
 * The frame around every routed page: skip link, navigation and the `<main>` landmark that hosts
 * the routed view on the one white sheet (docs/ux/redesign.md, section 6.0).
 *
 * The navigation is one component placed three ways: an expanded sidebar from 1024px (collapsible
 * to a rail), a rail from 600 to 1023px, and below 600px a top bar whose Menu button opens it in a
 * modal drawer. Each page owns its `h1`, so the product name is plain text.
 */
@Component({
  selector: 'rm-app-shell',
  imports: [Icon, RouterOutlet, SidebarNav, ThemeToggleComponent, ToastHost],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.rail]': "variant() === 'rail'" },
})
export class AppShell {
  protected readonly drawerId = nextUniqueId('rm-drawer');
  protected readonly sidebarId = nextUniqueId('rm-sidebar');
  protected readonly isDesktop = matchesMedia(DESKTOP_QUERY);
  protected readonly collapsed = signal(false);
  protected readonly drawerOpen = signal(false);

  private readonly hasSidebar = matchesMedia(MEDIUM_AND_UP_QUERY);
  protected readonly variant = computed<SidebarVariant>(() => {
    if (!this.hasSidebar()) {
      return 'drawer';
    }
    return !this.isDesktop() || this.collapsed() ? 'rail' : 'full';
  });
  protected readonly isDrawer = computed(() => this.variant() === 'drawer');

  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');
  private readonly menuButton = viewChild<ElementRef<HTMLButtonElement>>('menuButton');
  private readonly drawer = viewChild<ElementRef<HTMLDialogElement>>('drawer');

  constructor() {
    // Widening the window swaps the drawer for the sidebar and removes the dialog; the open flag
    // must not outlive it, or Menu would come back reporting an open menu.
    effect(() => {
      if (!this.isDrawer()) {
        this.drawerOpen.set(false);
      }
    });

    // A click on the scrim lands on the dialog element itself, not on its content. It is a mouse
    // shortcut: the close button and Escape are the keyboard ways.
    effect((onCleanup) => {
      const dialog = this.drawer()?.nativeElement;
      if (dialog === undefined) {
        return;
      }
      const closeOnScrim = (event: MouseEvent): void => {
        if (event.target === dialog) {
          this.closeDrawer();
        }
      };
      dialog.addEventListener('click', closeOnScrim);
      onCleanup(() => {
        dialog.removeEventListener('click', closeOnScrim);
      });
    });
  }

  /** A plain `#fragment` link would be resolved against `<base href>` and reload the route. */
  protected skipToMain(event: Event): void {
    event.preventDefault();
    this.main().nativeElement.focus();
  }

  protected toggleCollapsed(): void {
    this.collapsed.update((collapsed) => !collapsed);
  }

  /** Opens the drawer and puts focus on the first link, so Tab starts in the menu. */
  protected openDrawer(): void {
    const dialog = this.drawer()?.nativeElement;
    if (dialog === undefined) {
      return;
    }
    dialog.showModal();
    this.drawerOpen.set(true);
    dialog.querySelector<HTMLElement>('nav a')?.focus();
  }

  /** Close button, Escape and the scrim: focus goes back to Menu. */
  protected closeDrawer(): void {
    this.hideDrawer();
    this.menuButton()?.nativeElement.focus();
  }

  /** A destination was chosen: the page changes, so focus goes to the new page's `<main>`. */
  protected closeDrawerAfterNavigation(): void {
    if (this.drawerOpen()) {
      this.hideDrawer();
      this.main().nativeElement.focus();
    }
  }

  protected cancelDrawer(event: Event): void {
    event.preventDefault();
    this.closeDrawer();
  }

  private hideDrawer(): void {
    const dialog = this.drawer()?.nativeElement;
    if (dialog?.open === true) {
      dialog.close();
    }
    this.drawerOpen.set(false);
  }
}

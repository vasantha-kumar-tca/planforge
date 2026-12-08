import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { IconButton } from '../../../shared/ui/icon-button/icon-button';
import { Icon, type IconName } from '../../../shared/ui/icon/icon';
import { ThemeToggleComponent } from '../../theme/theme-toggle/theme-toggle.component';

/** `full`: icons and labels. `rail`: icons with a short label under each. `drawer`: full, in the mobile menu. */
export type SidebarVariant = 'full' | 'rail' | 'drawer';

interface NavLink {
  readonly label: string;
  /** The label shown under the icon in the rail; the full label stays the accessible name. */
  readonly shortLabel: string;
  readonly path: string;
  readonly icon: IconName;
}

const NAV_LINKS: readonly NavLink[] = [
  { label: 'Projects', shortLabel: 'Projects', path: '/projects', icon: 'nav-projects' },
  { label: 'Resource pool', shortLabel: 'Pool', path: '/resource-pool', icon: 'nav-pool' },
  { label: 'Skills', shortLabel: 'Skills', path: '/skills', icon: 'nav-skills' },
  { label: 'Settings', shortLabel: 'Settings', path: '/settings', icon: 'nav-settings' },
];

/**
 * The product mark and the main destinations, as one list that the shell places in the
 * sidebar, the rail or the drawer. It owns no state: the shell decides the variant and what the
 * collapse button and the close button do.
 */
@Component({
  selector: 'rm-sidebar-nav',
  imports: [Icon, IconButton, RouterLink, RouterLinkActive, ThemeToggleComponent],
  templateUrl: './sidebar-nav.html',
  styleUrl: './sidebar-nav.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'variant()' },
})
export class SidebarNav {
  readonly variant = input.required<SidebarVariant>();
  /** Shows the collapse button (only where the sidebar can be both expanded and a rail). */
  readonly collapsible = input(false);
  /** The id of the element the collapse button resizes (the shell's sidebar), for `aria-controls`. */
  readonly controlsId = input<string | null>(null);
  readonly collapseToggled = output();
  readonly closeRequested = output();
  /** A destination was chosen; the drawer closes on it. */
  readonly navigated = output();

  protected readonly links = NAV_LINKS;
  protected readonly isRail = computed(() => this.variant() === 'rail');
  protected readonly collapseLabel = computed(() =>
    this.isRail() ? 'Expand sidebar' : 'Collapse sidebar',
  );
  protected readonly collapseIcon = computed<IconName>(() =>
    this.isRail() ? 'expand' : 'collapse',
  );
}

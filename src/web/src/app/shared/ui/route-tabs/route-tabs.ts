import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Icon, type IconName } from '../icon/icon';

/** A quiet note after a tab's name: a count or a state. On a phone its words are visually hidden when it has an icon, or when `hiddenOnPhone` is set (they stay for screen readers). */
export interface RouteTabNote {
  readonly text: string;
  readonly icon?: IconName;
  readonly hiddenOnPhone?: boolean;
}

/** One tab: a visible name and the route it opens. */
export interface RouteTab {
  readonly label: string;
  /** A router link, absolute or relative to the route of the page that shows the tabs. */
  readonly link: string;
  readonly note?: RouteTabNote;
}

/**
 * Segmented pill tabs for the views of one page. They are links, not an ARIA tab widget: each
 * opens a route, and the current one carries `aria-current="page"`.
 */
@Component({
  selector: 'rm-route-tabs',
  imports: [Icon, RouterLink, RouterLinkActive],
  templateUrl: './route-tabs.html',
  styleUrl: './route-tabs.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RouteTabs {
  /** Names the navigation, for example "Project sections". */
  readonly label = input.required<string>();
  readonly tabs = input.required<readonly RouteTab[]>();
}

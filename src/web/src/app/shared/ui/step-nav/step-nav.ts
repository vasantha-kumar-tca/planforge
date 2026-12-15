import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Icon, type IconName } from '../icon/icon';

/** Done (checked), open (a link) or locked (visible, not a link). */
export type StepNavState = 'done' | 'open' | 'locked';

/** A short status after an open step's name. On a phone plain words are hidden; a warning icon stays. */
export interface StepNavNote {
  readonly text: string;
  readonly icon?: IconName;
}

/** One step of a numbered sequence. */
export interface StepNavItem {
  readonly label: string;
  /** A router link, absolute or relative to the route of the page that shows the steps. */
  readonly link: string;
  readonly state: StepNavState;
  readonly note?: StepNavNote;
}

/**
 * The checkpoints of one flow, numbered. Open and done steps are links (the current one carries
 * `aria-current="step"`); a locked step is plain text with a lock and its name, announced as locked, and no Tab stop.
 * Links get no underline: hover is a colour shift and focus is a ring.
 */
@Component({
  selector: 'rm-step-nav',
  imports: [Icon, RouterLink, RouterLinkActive],
  templateUrl: './step-nav.html',
  styleUrl: './step-nav.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StepNav {
  /** Names the navigation, for example "Project steps". */
  readonly label = input.required<string>();
  readonly items = input.required<readonly StepNavItem[]>();
}

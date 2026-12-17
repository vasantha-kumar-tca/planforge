import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Every icon the design uses (docs/ux/redesign.md, section 14.3). A name that is not in this
 * list fails the build, so a missing icon cannot reach the screen.
 */
export type IconName =
  | 'pencil'
  | 'trash'
  | 'more'
  | 'swap'
  | 'close'
  | 'menu'
  | 'back'
  | 'upload'
  | 'warning'
  | 'done'
  | 'check'
  | 'chevron'
  | 'chevron-right'
  | 'download'
  | 'nav-projects'
  | 'nav-pool'
  | 'nav-skills'
  | 'nav-settings'
  | 'ban'
  | 'clock'
  | 'collapse'
  | 'expand'
  | 'filter'
  | 'pin'
  | 'pin-off'
  | 'sun'
  | 'moon'
  | 'monitor'
  | 'history'
  | 'info'
  | 'lock'
  | 'message-square'
  | 'minus'
  | 'plus'
  | 'users'
  | 'app-window'
  | 'smartphone'
  | 'server'
  | 'cog'
  | 'database'
  | 'inbox'
  | 'hard-drive'
  | 'zap'
  | 'key-round'
  | 'box'
  | 'globe'
  | 'book-open';

/**
 * Icons from Lucide (ISC), see THIRD-PARTY-NOTICES.md. Paths copied from Lucide commit
 * 3eed6ae68ecea9ca3534f7ada9833ff9b00cd01a.
 *
 * A 16px inline SVG in the text colour, hidden from assistive technology: the text next to it, or
 * the label of the icon button around it, says the same thing. No package, no `innerHTML`.
 */
@Component({
  selector: 'rm-icon',
  templateUrl: './icon.html',
  styleUrl: './icon.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Icon {
  readonly name = input.required<IconName>();
}

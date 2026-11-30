import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Tells the user an action succeeded, without moving focus. The polite `role="status"` region is
 * always in the DOM (empty when there is no message), because a live region inserted together
 * with its text is often not announced. The owner clears `message` when the user starts the next
 * action; it never times out.
 */
@Component({
  selector: 'rm-status-message',
  templateUrl: './status-message.html',
  styleUrl: './status-message.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusMessage {
  readonly message = input<string | null>(null);
  /**
   * Set to false when the owner already announces the same text in its own live region, so a
   * screen reader does not hear it twice. The panel is then only visual.
   */
  readonly announce = input(true);
}

import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';

/**
 * A success message that floats over the page (docs/ux/design-system.md, Toast). Purely visual:
 * it is not a live region, because the page's own `role="status"` region announces the same text.
 * The owner decides how long it stays; this component has no service and no timer.
 */
@Component({
  selector: 'rm-toast',
  imports: [Button, Icon, IconButton],
  templateUrl: './toast.html',
  styleUrl: './toast.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Toast {
  readonly message = input.required<string>();
  /** The label of the one optional action button, for example "Undo". */
  readonly actionLabel = input<string | null>(null);
  readonly closed = output();
  readonly actionClicked = output();
}

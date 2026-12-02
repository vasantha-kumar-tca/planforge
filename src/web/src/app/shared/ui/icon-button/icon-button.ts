import { ChangeDetectionStrategy, Component, input, signal } from '@angular/core';
import { nextUniqueId } from '../unique-id';

/**
 * A 32px button that holds one icon: `<button rmIconButton type="button" label="Edit Atlas">`.
 * Project an `<rm-icon>` as content.
 *
 * The required `label` is the accessible name and the text of a tooltip that opens below the
 * button on hover and on keyboard focus. It stays while the pointer is over it and closes with
 * Escape (WCAG 1.4.13). The tooltip element is always in the DOM and the button points to it with
 * `aria-describedby`, so its text is attached at rest; it is visually hidden until shown. On a
 * screen that cannot hover it is never shown.
 */
@Component({
  selector: 'button[rmIconButton]',
  templateUrl: './icon-button.html',
  styleUrl: './icon-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[attr.aria-label]': 'label()',
    '[attr.aria-describedby]': 'tooltipId',
    '(mouseenter)': 'showTip()',
    '(mouseleave)': 'hideTip()',
    '(focus)': 'showTip()',
    '(blur)': 'hideTip()',
    '(document:keydown.escape)': 'hideTip()',
  },
})
export class IconButton {
  /** What the button does, for example "Edit Atlas". */
  readonly label = input.required<string>();

  protected readonly tooltipId = nextUniqueId('rm-icon-button-tip');
  protected readonly tipVisible = signal(false);

  protected showTip(): void {
    this.tipVisible.set(true);
  }

  protected hideTip(): void {
    this.tipVisible.set(false);
  }
}

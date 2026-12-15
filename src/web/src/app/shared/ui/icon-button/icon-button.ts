import { CdkConnectedOverlay } from '@angular/cdk/overlay';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { nextUniqueId } from '../unique-id';
import { TOOLTIP_POSITIONS, TOOLTIP_VIEWPORT_MARGIN_PX } from './tooltip-positions';

/**
 * A 32px button that holds one icon: `<button rmIconButton type="button" label="Edit Atlas">`.
 * Project an `<rm-icon>` as content.
 *
 * The required `label` is the accessible name and the text of a tooltip that opens on hover and
 * on keyboard focus. The tooltip lives in the top layer (a CDK overlay, as the select field's
 * list does), so no dialog, panel or table can clip it. It opens below the button, centred, and
 * moves sideways or above when there is no room. It stays while the pointer is over the button or
 * the tooltip and closes with Escape (WCAG 1.4.13), on blur and on click, so it never covers a
 * menu the button opens. A visually hidden copy of the text is always in the DOM and the button
 * points to it with `aria-describedby`, so the description is attached at rest; the visible copy
 * is `aria-hidden`. On a screen that cannot hover the tooltip is never shown.
 */
@Component({
  selector: 'button[rmIconButton]',
  imports: [CdkConnectedOverlay],
  templateUrl: './icon-button.html',
  styleUrl: './icon-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[attr.aria-label]': 'label()',
    '[attr.aria-describedby]': 'tooltipId',
    '(mouseenter)': 'showTip()',
    '(mouseleave)': 'onButtonLeave($event)',
    '(focus)': 'showTip()',
    '(blur)': 'hideTip()',
    '(click)': 'hideTip()',
    '(document:keydown.escape)': 'hideTip()',
  },
})
export class IconButton {
  /** What the button does, for example "Edit Atlas". */
  readonly label = input.required<string>();

  /** A keyboard shortcut for the same action, for example "F2"; the tooltip shows it after the label. */
  readonly shortcut = input<string | null>(null);

  protected readonly host: HTMLElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly positions = TOOLTIP_POSITIONS;
  protected readonly viewportMargin = TOOLTIP_VIEWPORT_MARGIN_PX;
  protected readonly tipText = computed(() => {
    const shortcut = this.shortcut();
    return shortcut === null ? this.label() : `${this.label()} (${shortcut})`;
  });
  protected readonly tooltipId = nextUniqueId('rm-icon-button-tip');
  protected readonly tipVisible = signal(false);

  protected showTip(): void {
    this.tipVisible.set(true);
  }

  protected hideTip(): void {
    this.tipVisible.set(false);
  }

  /** The pointer left the button: keep the tooltip when it moved onto the tooltip. */
  protected onButtonLeave(event: MouseEvent): void {
    const target = event.relatedTarget;
    const movedOntoTip = target instanceof Element && target.closest('.tooltip-hit-area') !== null;
    if (!movedOntoTip) {
      this.hideTip();
    }
  }

  /** The pointer left the tooltip: keep it when it moved back onto the button or its icon. */
  protected onTipLeave(event: MouseEvent): void {
    const target = event.relatedTarget;
    if (!(target instanceof Node && this.host.contains(target))) {
      this.hideTip();
    }
  }
}

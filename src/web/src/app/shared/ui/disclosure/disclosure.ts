import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { type HeadingLevel } from '../heading-level';
import { Icon } from '../icon/icon';
import { nextUniqueId } from '../unique-id';

/**
 * A section that opens and closes. The title is a real heading holding one button (chevron, title,
 * optional one-line hint) that carries `aria-expanded` and `aria-controls`; the projected body is
 * hidden while closed. The owner may bind `[open]` to pick the starting state.
 */
@Component({
  selector: 'rm-disclosure',
  imports: [Icon, NgTemplateOutlet],
  templateUrl: './disclosure.html',
  styleUrl: './disclosure.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Disclosure {
  readonly heading = input.required<string>();
  /** A short phrase after the title that stays visible while closed. */
  readonly hint = input<string | null>(null);
  readonly level = input<HeadingLevel>(3);
  readonly open = model(false);

  protected readonly bodyId = nextUniqueId('rm-disclosure-body');

  protected toggle(): void {
    this.open.update((open) => !open);
  }
}

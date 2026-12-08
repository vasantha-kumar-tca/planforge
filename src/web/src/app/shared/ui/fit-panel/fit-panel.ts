import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * A plain panel (docs/ux/design-system.md, "Panel"): a frame with a header and a body. Project
 * the heading, count and actions into the `[fitPanelHeader]` slot; everything else is the body.
 *
 * The panel never scrolls and never caps its height. The page's `rm-view` owns the one scroll
 * root, and a sticky table header inside the panel sticks to it. The name is a leftover from the
 * fit-to-screen mode it used to implement (ADR 0035).
 */
@Component({
  selector: 'rm-fit-panel',
  templateUrl: './fit-panel.html',
  styleUrl: './fit-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FitPanel {}

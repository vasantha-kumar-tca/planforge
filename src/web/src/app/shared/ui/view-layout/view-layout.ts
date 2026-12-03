import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * The one grid every routed view uses (docs/ux/redesign.md, section 4). Project content into the
 * slots, top to bottom:
 *
 * - `[rmViewHeader]`: the h1, meta and Edit.
 * - `[rmViewTabs]`: `rm-route-tabs` (project views only).
 * - `[rmViewSummary]`: the h2 and `rm-summary-line`.
 * - `[rmViewFilters]`: a filter bar that stays put above the content.
 * - `[rmViewError]`: an error or notice that must stay visible.
 * - the default slot: the content, inside the only scroll root.
 * - `[rmViewPanel]`: `rm-details-panel`, a column beside the content from 1200px.
 * - `[rmViewActions]`: `rm-action-bar`.
 *
 * L1 to L3: `html` and `body` never scroll. Every slot except the content is a grid row, not a
 * sticky element, so nothing can be scrolled underneath it. The content is the one element marked
 * `data-scroll-root`. A slot with nothing in it takes no room. Replaces `FitPanel`.
 */
@Component({
  selector: 'rm-view',
  templateUrl: './view-layout.html',
  styleUrl: './view-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ViewLayout {}

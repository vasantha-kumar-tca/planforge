import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * The bar at the bottom of a view for the view's main actions, aligned to the right. Project
 * buttons as content. Put it in the `[rmViewActions]` slot of `rm-view`, which keeps it outside
 * the scroll root. The surface is opaque with a divider above it.
 */
@Component({
  selector: 'rm-action-bar',
  template: '<ng-content />',
  styleUrl: './action-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActionBar {}

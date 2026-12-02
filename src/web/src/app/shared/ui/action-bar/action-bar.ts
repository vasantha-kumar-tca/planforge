import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * The bar at the bottom of a view for the view's main actions, aligned to the right. Project
 * buttons as content and name the bar for the view (`label="Blueprint actions"`). Put it in the
 * `[rmViewActions]` slot of `rm-view`, which keeps it outside the scroll root. The surface is
 * opaque with a divider above it.
 */
@Component({
  selector: 'rm-action-bar',
  template: '<footer class="bar" [attr.aria-label]="label()"><ng-content /></footer>',
  styleUrl: './action-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActionBar {
  /** Says which view the actions belong to, for example "Blueprint actions". */
  readonly label = input.required<string>();
}

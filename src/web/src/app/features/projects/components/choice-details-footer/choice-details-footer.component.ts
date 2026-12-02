import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';

/**
 * The actions of the details panel for one blueprint choice: mark it as reviewed and swap it.
 * Use it with the `rmPanelFooter` attribute so the panel keeps it below the scrolling body.
 * A read-only blueprint shows no actions, so the footer is not rendered then. While a decision is
 * being applied the actions stay in place but cannot be used.
 */
@Component({
  selector: 'rm-choice-details-footer',
  imports: [Button],
  templateUrl: './choice-details-footer.component.html',
  styleUrl: './choice-details-footer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChoiceDetailsFooterComponent {
  readonly layer = input.required<string>();
  readonly reviewed = input(false);
  readonly isSwapped = input(false);
  readonly disabled = input(false);
  readonly toggleReviewed = output();
  readonly swap = output();
}

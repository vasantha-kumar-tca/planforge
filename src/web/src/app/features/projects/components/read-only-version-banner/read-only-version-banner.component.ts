import {
  ChangeDetectionStrategy,
  afterNextRender,
  Component,
  ElementRef,
  inject,
  input,
  output,
} from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { Button } from '../../../../shared/ui/button/button';
import { BACK_TO_CURRENT_LABEL } from '../../data-access/plan-version-messages';

/** Tells the user an older version is on screen, and offers the way back or a restore. */
@Component({
  selector: 'rm-read-only-version-banner',
  imports: [Button, Icon],
  templateUrl: './read-only-version-banner.component.html',
  styleUrl: './read-only-version-banner.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReadOnlyVersionBannerComponent {
  readonly number = input.required<number>();
  readonly latestNumber = input.required<number>();
  readonly canRestore = input(true);

  readonly backRequested = output();
  readonly restoreRequested = output();

  protected readonly backLabel = BACK_TO_CURRENT_LABEL;

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef);
    // The banner appears when an older version has loaded: its text takes focus, so a screen reader says where the user is.
    afterNextRender(() => {
      host.nativeElement.querySelector<HTMLElement>('[data-banner-text]')?.focus();
    });
  }
}

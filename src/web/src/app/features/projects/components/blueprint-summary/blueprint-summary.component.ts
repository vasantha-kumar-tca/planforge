import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  Injector,
  afterNextRender,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { type TechChoice } from '../../models/planning.model';
import { BlueprintChoiceComponent } from '../blueprint-choice/blueprint-choice.component';

/** The approved blueprint, read-only. Task breakdown does not exist yet and is not faked. */
@Component({
  selector: 'rm-blueprint-summary',
  imports: [BlueprintChoiceComponent, Button, DatePipe],
  templateUrl: './blueprint-summary.component.html',
  styleUrl: './blueprint-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintSummaryComponent {
  readonly choices = input.required<readonly TechChoice[]>();
  readonly approvedAt = input<string | null>(null);
  /** Move focus to the heading when it appears, because the user just approved. */
  readonly takeFocus = input(false);
  readonly busy = input(false);
  readonly startNewRequested = output();

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  constructor() {
    afterNextRender(
      () => {
        if (this.takeFocus()) {
          this.focusHeading();
        }
      },
      { injector: inject(Injector) },
    );
  }

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }
}

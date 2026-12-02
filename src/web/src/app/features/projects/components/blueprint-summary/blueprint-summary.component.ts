import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { type TechChoice } from '../../models/planning.model';
import { BlueprintChoiceComponent } from '../blueprint-choice/blueprint-choice.component';

export const BLUEPRINT_START_ERROR_ID = 'blueprint-start-error';
const BLUEPRINT_START_HINT_ID = 'blueprint-start-hint';

/**
 * The approved blueprint, read-only, for a run approved before task planning existed: the only
 * action is Start new run. The page moves focus to the heading with `focusHeading`.
 */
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
  readonly busy = input(false);
  /** The message of a failed start, shown by the page in its alert area; the button is described by it. */
  readonly startError = input<string | null>(null);
  readonly startNewRequested = output();

  protected readonly hintId = BLUEPRINT_START_HINT_ID;
  /** The hint always; the page's start error too, only while there is one. */
  protected readonly startDescribedBy = computed(() =>
    this.startError() === null
      ? BLUEPRINT_START_HINT_ID
      : `${BLUEPRINT_START_HINT_ID} ${BLUEPRINT_START_ERROR_ID}`,
  );

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }
}

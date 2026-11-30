import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';

/**
 * The project's name, length and the Edit button. The heading takes focus when the page asks
 * (on arrival and after a reload), so the page decides when; this only shows and reports Edit.
 */
@Component({
  selector: 'rm-project-header',
  imports: [Button],
  templateUrl: './project-header.component.html',
  styleUrl: './project-header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectHeaderComponent {
  readonly name = input.required<string>();
  readonly durationWeeks = input.required<number>();
  readonly editRequested = output();

  protected readonly weeksLabel = computed(() => {
    const weeks = this.durationWeeks();
    return `${String(weeks)} ${weeks === 1 ? 'week' : 'weeks'}`;
  });
  protected readonly editLabel = computed(() => `Edit project ${this.name()}`);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly editButton = viewChild.required<string, ElementRef<HTMLElement>>('edit', {
    read: ElementRef,
  });

  focusHeading(): void {
    this.heading().nativeElement.focus();
  }

  focusEdit(): void {
    this.editButton().nativeElement.focus();
  }
}

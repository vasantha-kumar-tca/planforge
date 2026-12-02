import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { formatCount } from '../../../../shared/format/format-count';
import { IconButton } from '../../../../shared/ui/icon-button/icon-button';
import { Icon } from '../../../../shared/ui/icon/icon';

/**
 * The top of a project: a way back to the list, the project's name as the page heading, its
 * length and number of documents, and the pencil that edits it. The heading takes focus when the
 * frame asks (on arrival and after a reload), so the frame decides when; this only shows and
 * reports the pencil.
 */
@Component({
  selector: 'rm-project-header',
  imports: [Icon, IconButton, RouterLink],
  templateUrl: './project-header.component.html',
  styleUrl: './project-header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectHeaderComponent {
  readonly name = input.required<string>();
  readonly durationWeeks = input.required<number>();
  readonly documentCount = input.required<number>();
  readonly editRequested = output();

  protected readonly meta = computed(
    () =>
      `${formatCount(this.durationWeeks(), 'week', 'weeks')} · ${formatCount(this.documentCount(), 'document', 'documents')}`,
  );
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
